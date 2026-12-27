#if UNITY_ANDROID
using System;
using System.IO;
using System.Xml;
using Seep.Core.Config;
using UnityEditor.Android;
using UnityEditor.Build;

namespace Seep.Editor
{
    /// <summary>
    /// Adds to Unity's Android manifest: links that open the app (seepgame://room and seepgame://login), backup rules that leave out
    /// the online sign-in, notifications, and unencrypted traffic only for test builds with an http server.
    /// </summary>
    internal sealed class AppManifest : IPostGenerateGradleAndroidProject
    {
        private const string Android = "http://schemas.android.com/apk/res/android";

        private const string PushService = "com.seep.push.SeepPush";
        private const string PushLibrary = "com.google.firebase:firebase-messaging:25.1.3";
        private const string UpdateLibrary = "com.google.android.play:app-update:2.1.0";

        /// <summary>The white symbol in the status bar.</summary>
        private const string Spade = "<vector xmlns:android=\"" + Android + "\" android:width=\"24dp\" android:height=\"24dp\" android:viewportWidth=\"24\" android:viewportHeight=\"24\">" +
            "<path android:fillColor=\"#FFFFFF\" android:pathData=\"M12,2 C10,6 4,9 4,13.5 C4,16 6,17.5 8,17.5 C9.5,17.5 10.7,16.8 11.3,15.8 C11.2,18 10.5,20 9,22 L15,22 C13.5,20 12.8,18 12.7,15.8 C13.3,16.8 14.5,17.5 16,17.5 C18,17.5 20,16 20,13.5 C20,9 14,6 12,2 Z\"/></vector>";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var xml = new XmlDocument();
            xml.Load(file);
            var names = new XmlNamespaceManager(xml.NameTable);
            names.AddNamespace("android", Android);
            if (!(xml.SelectSingleNode("//application") is XmlElement app) ||
                !(xml.SelectSingleNode("//activity[intent-filter/category/@android:name='android.intent.category.LAUNCHER']", names) is XmlElement activity))
                throw new BuildFailedException("Unity's manifest has changed; check " + file);

            void Set(XmlElement element, string name, string value) => element.SetAttribute(name, Android, value);
            XmlElement Add(XmlNode parent, string tag, string name, string value)
            {
                XmlElement element = xml.CreateElement(tag);
                if (name != null) Set(element, name, value);
                parent.AppendChild(element);
                return element;
            }

            Set(app, "fullBackupContent", "@xml/backup_before_12");
            Set(app, "dataExtractionRules", "@xml/backup_rules");
            if (AppConfig.Load(".env").ServerUrl.StartsWith("http:", StringComparison.Ordinal)) Set(app, "usesCleartextTraffic", "true");
            Set(activity, "launchMode", "singleTask");
            if (xml.SelectSingleNode("//data[@android:scheme='seepgame']", names) == null)
            {
                XmlElement filter = Add(activity, "intent-filter", null, null);
                Add(filter, "action", "name", "android.intent.action.VIEW");
                Add(filter, "category", "name", "android.intent.category.DEFAULT");
                Add(filter, "category", "name", "android.intent.category.BROWSABLE");
                Set(Add(filter, "data", "scheme", "seepgame"), "host", "room");
                Set(Add(filter, "data", "scheme", "seepgame"), "host", "login");
            }
            if (xml.SelectSingleNode($"//service[@android:name='{PushService}']", names) == null)
            {
                XmlElement service = Add(app, "service", "name", PushService);
                Set(service, "exported", "false");
                Add(Add(service, "intent-filter", null, null), "action", "name", "com.google.firebase.MESSAGING_EVENT");
                Add(xml.DocumentElement, "uses-permission", "name", "android.permission.POST_NOTIFICATIONS");
            }
            xml.Save(file);
            File.AppendAllText(Path.Combine(path, "build.gradle"), $"\ndependencies {{ implementation '{PushLibrary}'; implementation '{UpdateLibrary}' }}\n");
            string icons = Path.Combine(path, "src/main/res/drawable");
            Directory.CreateDirectory(icons);
            File.WriteAllText(Path.Combine(icons, "ic_turn.xml"), Spade);

            string folder = Path.Combine(path, "src/main/res/xml");
            Directory.CreateDirectory(folder);
            const string noSignIn = "<exclude domain=\"sharedpref\" path=\".\"/>";
            File.WriteAllText(Path.Combine(folder, "backup_before_12.xml"), $"<full-backup-content>{noSignIn}</full-backup-content>");
            File.WriteAllText(Path.Combine(folder, "backup_rules.xml"), $"<data-extraction-rules><cloud-backup>{noSignIn}</cloud-backup><device-transfer>{noSignIn}</device-transfer></data-extraction-rules>");
        }
    }
}
#endif
