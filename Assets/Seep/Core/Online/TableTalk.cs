using System;
using System.Collections.Generic;

namespace Seep.Core.Online
{
    /// <summary>
    /// The only messages players can send. There is no free text. Only the name of the message travels, and every phone shows its
    /// own text for it. The first eight, except WellPlayed, are no longer offered but may still arrive from an older app.
    /// </summary>
    public enum TableTalk
    {
        Hello, GoodLuck, WellPlayed, NiceSeep, Thanks, SlowNetwork, GoodGame, PlayAgain,
        MyHouse, TimeToSweep, WorstCards, GoodCards, NiceHouse, Sweep, PartnerHelp, Sorry, HaHa,
        FaceSmile, FaceLaugh, FaceWow, FaceSad,
    }

    /// <summary>The first two and LeavesGames are no longer offered but may still arrive from an older app.</summary>
    public enum ReportReason { Name, Messages, Cheating, LeavesGames, Spam, Abuse, Other }

    /// <summary>What the pages offer, in this order.</summary>
    public static class TalkMenu
    {
        public static readonly IReadOnlyList<TableTalk> Messages = new[]
        {
            TableTalk.MyHouse, TableTalk.TimeToSweep, TableTalk.WorstCards, TableTalk.GoodCards, TableTalk.NiceHouse,
            TableTalk.Sweep, TableTalk.PartnerHelp, TableTalk.Sorry, TableTalk.WellPlayed, TableTalk.HaHa,
        };

        public static readonly IReadOnlyList<TableTalk> Faces = new[] { TableTalk.FaceSmile, TableTalk.FaceLaugh, TableTalk.FaceWow, TableTalk.FaceSad };

        public static readonly IReadOnlyList<ReportReason> Reasons = new[] { ReportReason.Spam, ReportReason.Abuse, ReportReason.Cheating, ReportReason.Other };

        public static bool IsFace(TableTalk talk) => talk >= TableTalk.FaceSmile;
    }

    /// <summary>
    /// Keeps one player from flooding the table: a few messages and faces in a short time, then a pause. The same message twice in
    /// a row is dropped without counting. The server decides with it; the app uses it for bots and to show the wait.
    /// </summary>
    public sealed class TalkLimit
    {
        public const int Burst = 3;
        public const double WindowSeconds = 10;
        public const double RepeatSeconds = 4;

        private readonly Queue<double> _sent = new Queue<double>();
        private readonly int _burst;
        private readonly double _window;
        private TableTalk? _last;
        private double _lastAt;

        public TalkLimit(int burst = Burst, double windowSeconds = WindowSeconds) => (_burst, _window) = (burst, windowSeconds);

        /// <summary>Seconds until the next message is allowed; 0 when one can be sent now.</summary>
        public double Wait(double now)
        {
            while (_sent.Count > 0 && now - _sent.Peek() >= _window) _sent.Dequeue();
            return _sent.Count < _burst ? 0 : Math.Max(0, _window - (now - _sent.Peek()));
        }

        public bool IsRepeat(TableTalk talk, double now) => _last == talk && now - _lastAt < RepeatSeconds;

        /// <summary>Counts the message and returns true, or returns false when it must not be shown.</summary>
        public bool Allow(TableTalk talk, double now)
        {
            if (Wait(now) > 0 || IsRepeat(talk, now)) return false;
            _sent.Enqueue(now);
            (_last, _lastAt) = (talk, now);
            return true;
        }
    }
}
