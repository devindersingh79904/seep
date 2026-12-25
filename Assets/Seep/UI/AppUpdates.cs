using System;
using System.Net.Http;
using System.Threading.Tasks;
using Seep.Core.Config;
using Seep.Core.Profile;
using Seep.UI.Screens;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI
{
    /// <summary>
    /// Tells the player about a new version. An ordinary one is offered on the home page and can wait; a critical one covers every
    /// page. Neither interrupts a match or a room, and without an answer from Google Play nothing is shown.
    /// </summary>
    internal sealed class AppUpdates : IDisposable
    {
        private const string LaterVersionKey = "update.later.version";
        private const string LaterDayKey = "update.later.day";
        private const float PollSeconds = 0.5f;
        private const int NotesSeconds = 4;
        private const int NotesBytes = 4096;

        private readonly App _app;
        private readonly IUpdateSource _source;
        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(NotesSeconds), MaxResponseContentBufferSize = NotesBytes };
        private Task<string> _notes;
        private Language _notesLanguage;
        private VisualElement _shown;
        private float _nextPoll;
        private bool _started, _installLater;

        public AppUpdates(App app, IUpdateSource source)
        {
            _app = app;
            _source = source;
        }

        /// <summary>The app cannot be used before it is updated.</summary>
        public bool IsRequired { get; private set; }

        private static int Today => (int)(DateTime.UtcNow - DateTime.UnixEpoch).TotalDays;

        /// <summary>At launch and whenever the player comes back to the app.</summary>
        public void Check() => _source?.Check();

        /// <summary>Called every frame; asks for news twice a second.</summary>
        public void Update()
        {
            if (_source == null || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + PollSeconds;
            if (!(_source.State is UpdateState state)) return;
            UpdateAdvice advice = UpdatePolicy.Decide(state, PlayerPrefs.GetInt(LaterVersionKey), PlayerPrefs.GetInt(LaterDayKey), Today);
            IsRequired = advice == UpdateAdvice.Require;
            if (_shown?.parent != null)
            {
                // Updated in the meantime, in Google Play itself.
                if (advice == UpdateAdvice.None) _shown.RemoveFromHierarchy();
                return;
            }
            bool failed = _started && _source.Outcome == UpdateOutcome.Failed;
            if (_started && _source.Outcome == UpdateOutcome.Running || !MayShow(advice)) return;
            if (_started && _source.Outcome == UpdateOutcome.Declined && !IsRequired) PutOff(state.VersionCode);
            else if (failed) ShowFailed(state.VersionCode);
            else if (IsRequired) Ask("updateNeededTitle", Strings.Get("updateNeededBody"), "updateNow", () => Start(true));
            else if (advice == UpdateAdvice.Install && !_installLater) Ask("updateReadyTitle", Strings.Get("updateReadyBody"), "updateRestart", Install, () => _installLater = true);
            else if (advice == UpdateAdvice.Offer && !_started && NotesAreIn()) Ask("updateTitle", Notes, "updateNow", () => Start(false), () => PutOff(state.VersionCode));
        }

        public void Dispose() => _http.Dispose();

        private bool MayShow(UpdateAdvice advice)
        {
            if (_app.CurrentScreen is GameScreen || _app.Online?.Room != null) return false;
            return advice == UpdateAdvice.Require || (_app.CurrentScreen is HomeScreen && _app.Root.Q("dialog") == null);
        }

        private void Ask(string title, string body, string yes, Action onYes, Action onLater = null) =>
            _shown = Ui.Dialog(_app.Root, Strings.Get(title), body, Strings.Get(yes), "btn-primary", onYes, onLater == null ? null : Strings.Get("later"), onLater);

        private void ShowFailed(int version)
        {
            _shown = Ui.Dialog(_app.Root, Strings.Get(IsRequired ? "updateNeededTitle" : "updateTitle"), Strings.Get("updateFailed"), Strings.Get("openStore"), "btn-primary", () =>
            {
                _started = false;
                if (!IsRequired) PutOff(version);
                _source.OpenStore();
            }, Strings.Get(IsRequired ? "tryAgain" : "later"), () =>
            {
                if (IsRequired) Start(true);
                else PutOff(version);
            });
        }

        private void Start(bool immediate)
        {
            _started = true;
            _source.Start(immediate);
        }

        private void Install()
        {
            _app.SaveMatch();
            _started = _installLater = true;
            _source.Install();
        }

        private void PutOff(int version)
        {
            _started = false;
            PlayerPrefs.SetInt(LaterVersionKey, version);
            PlayerPrefs.SetInt(LaterDayKey, Today);
            PlayerPrefs.Save();
        }

        // ---- What is new ----

        /// <summary>Google Play does not tell the app what is new, so the game server is asked. A general sentence is shown without it.</summary>
        private string Notes => _notes.Status == TaskStatus.RanToCompletion && !string.IsNullOrWhiteSpace(_notes.Result) ? _notes.Result.Trim() : Strings.Get("updateBody");

        private bool NotesAreIn()
        {
            if (_notes == null || _notesLanguage != Strings.Language)
            {
                _notesLanguage = Strings.Language;
                _notes = _app.ServerAddress == null ? Task.FromResult(string.Empty) : _http.GetStringAsync(_app.ServerAddress + "/whatsnew?lang=" + _notesLanguage);
            }
            return _notes.IsCompleted;
        }
    }
}
