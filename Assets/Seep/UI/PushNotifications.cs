using Seep.Core.Online;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Seep.UI
{
    /// <summary>
    /// Registers this phone for "your turn" notifications of online matches. Does nothing when the server sends none, when the
    /// player switched them off, or outside Android.
    /// </summary>
    internal sealed class PushNotifications
    {
        private const string Permission = "android.permission.POST_NOTIFICATIONS";

        private readonly OnlineClient _online;
        private string _started, _sent, _sentFor;
        private bool _asked;

        public PushNotifications(OnlineClient online) => _online = online;

        public bool IsAvailable => _online.PushSetup != null;

        /// <summary>Called every frame; cheap when there is nothing to do.</summary>
        public void Update(bool wanted)
        {
            if (_online.Connection != ConnectionState.Online || _online.PushSetup == null) return;
            if (wanted) Start(_online.PushSetup);
            string token = wanted ? Phone.Token : null;
            if (string.IsNullOrEmpty(token)) token = null;
            // A new sign-in starts without a phone, so the same token has to be sent again.
            if (_sentFor != _online.Token) (_sent, _sentFor) = (null, _online.Token);
            if (token != _sent)
            {
                _sent = token;
                _online.SetPushToken(token);
            }
            // Android's question stops the game, so it comes before a match is looked for.
            if (!wanted || _asked || _online.Room != null || _online.Game != null) return;
            _asked = true;
            Phone.AskPermission(Permission);
        }

        public static void SetVisible(bool visible) => Phone.SetVisible(visible);

        public static void SetTexts() => Phone.SetTexts(Strings.Get("pushTitle"), Strings.Get("pushText"));

        private void Start(JsonObject setup)
        {
            string app = setup.Text("appId");
            if (_started == app) return;
            _started = app;
            Phone.Start(setup.Text("projectId"), app, setup.Text("apiKey"), setup.Text("senderId"));
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static class Phone
        {
            private static readonly AndroidJavaClass Push = new AndroidJavaClass("com.seep.push.SeepPush");

            public static string Token => Time.frameCount % 30 == 0 || _token != null ? _token ??= Read() : null;

            private static string _token;

            private static AndroidJavaObject Activity => AndroidApplication.currentActivity;

            public static void Start(string project, string app, string key, string sender) => Push.CallStatic("start", Activity, project, app, key, sender);

            public static void SetVisible(bool visible) => Push.CallStatic("setVisible", Activity, visible);

            public static void SetTexts(string title, string text) => Push.CallStatic("setTexts", Activity, title, text);

            public static void AskPermission(string permission)
            {
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) UnityEngine.Android.Permission.RequestUserPermission(permission);
            }

            private static string Read()
            {
                string token = Push.CallStatic<string>("token");
                return token.Length == 0 ? null : token;
            }
        }
#else
        private static class Phone
        {
            public static string Token => null;

            public static void Start(string project, string app, string key, string sender) { }

            public static void SetVisible(bool visible) { }

            public static void SetTexts(string title, string text) { }

            public static void AskPermission(string permission) { }
        }
#endif
    }
}
