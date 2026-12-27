using System.Linq;
using Seep.Core.Config;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Seep.UI
{
    /// <summary>What became of the last update that was started; the same numbers as in SeepUpdate.java.</summary>
    internal enum UpdateOutcome { None, Running, Accepted, Declined, Failed }

    /// <summary>Where new versions come from. Replaced by automated tests.</summary>
    internal interface IUpdateSource
    {
        /// <summary>Null until there is an answer.</summary>
        UpdateState? State { get; }

        UpdateOutcome Outcome { get; }

        void Check();

        /// <param name="immediate">True: Play covers the app until the update is done. False: it loads while the player plays.</param>
        void Start(bool immediate);

        /// <summary>Restarts the app in the version that was downloaded.</summary>
        void Install();

        void OpenStore();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>Google Play, through SeepUpdate.java.</summary>
    internal sealed class PlayStoreUpdates : IUpdateSource
    {
        // Values of InstallStatus in Google's library.
        private const int Pending = 1, Downloading = 2, Installing = 3, Downloaded = 11;

        private readonly AndroidJavaClass _java = new AndroidJavaClass("com.seep.update.SeepUpdate");

        public UpdateState? State
        {
            get
            {
                string text = _java.CallStatic<string>("state");
                if (text.Length == 0) return null;
                int[] parts = text.Split(',').Select(int.Parse).ToArray();
                return new UpdateState(parts[0] == 1, parts[1] == Pending || parts[1] == Downloading || parts[1] == Installing, parts[1] == Downloaded, parts[2], parts[3]);
            }
        }

        public UpdateOutcome Outcome => (UpdateOutcome)_java.CallStatic<int>("outcome");

        public void Check() => _java.CallStatic("check", AndroidApplication.currentActivity);

        public void Start(bool immediate) => _java.CallStatic("start", AndroidApplication.currentActivity, immediate);

        public void Install() => _java.CallStatic("install", AndroidApplication.currentActivity);

        public void OpenStore() => Application.OpenURL("https://play.google.com/store/apps/details?id=" + Application.identifier);
    }
#endif
}
