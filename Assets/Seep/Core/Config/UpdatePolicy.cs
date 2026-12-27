namespace Seep.Core.Config
{
    /// <summary>What Google Play says about a newer version of the app.</summary>
    public readonly struct UpdateState
    {
        public UpdateState(bool isAvailable, bool isDownloading, bool isDownloaded, int versionCode, int priority)
        {
            IsAvailable = isAvailable;
            IsDownloading = isDownloading;
            IsDownloaded = isDownloaded;
            VersionCode = versionCode;
            Priority = priority;
        }

        public bool IsAvailable { get; }
        public bool IsDownloading { get; }
        public bool IsDownloaded { get; }
        public int VersionCode { get; }

        /// <summary>0 to 5, set when the release is uploaded.</summary>
        public int Priority { get; }
    }

    public enum UpdateAdvice { None, Offer, Install, Require }

    /// <summary>Decides whether the player is told about a new version, and whether they may go on without it.</summary>
    public static class UpdatePolicy
    {
        /// <summary>A release with this priority or a higher one cannot be put off.</summary>
        public const int CriticalPriority = 4;

        /// <summary>Days before a version that was put off is offered again.</summary>
        public const int QuietDays = 3;

        /// <param name="laterVersion">The version last put off, or 0.</param>
        /// <param name="laterDay">The day that happened, counted like <paramref name="today"/>.</param>
        public static UpdateAdvice Decide(UpdateState state, int laterVersion, int laterDay, int today)
        {
            if (!state.IsAvailable) return UpdateAdvice.None;
            if (state.Priority >= CriticalPriority) return UpdateAdvice.Require;
            if (state.IsDownloaded) return UpdateAdvice.Install;
            if (state.IsDownloading) return UpdateAdvice.None;
            // A clock that was set back must not silence the offer for longer.
            bool quiet = laterVersion == state.VersionCode && today >= laterDay && today - laterDay < QuietDays;
            return quiet ? UpdateAdvice.None : UpdateAdvice.Offer;
        }
    }
}
