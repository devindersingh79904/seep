using UnityEngine.Accessibility;

namespace Seep.UI
{
    /// <summary>Speaks short news, such as whose turn it is, when TalkBack or VoiceOver is on.</summary>
    internal static class ScreenReader
    {
        /// <summary>The last thing said, for automated tests.</summary>
        internal static string Last { get; private set; } = string.Empty;

        public static void Say(string text)
        {
            Last = text;
            if (AssistiveSupport.isScreenReaderEnabled) AssistiveSupport.notificationDispatcher.SendAnnouncement(text);
        }
    }
}
