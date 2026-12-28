using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Profile;
using Seep.Audio;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>The score of one deal between the deals of a baazi.</summary>
    internal static class DealSummary
    {
        public static VisualElement Build(IGame game, int ownSide, Action next, Action home)
        {
            TableSnapshot s = game.State;
            DealScore deal = s.Deals[s.Deals.Count - 1];
            string[] names = Names(game.Seats, ownSide, !game.IsPassAndPlay);
            int own = deal.Total(ownSide), theirs = deal.Total(1 - ownSide), lead = ownSide == 0 ? deal.Lead : -deal.Lead;
            string title = own == theirs ? Strings.Get("dealLevel") : Strings.Get("dealWon", names[own > theirs ? 0 : 1], Math.Abs(own - theirs));
            Button go = Ui.Button(Strings.Get("nextDeal"), "btn-primary", next);
            go.name = "next";
            VisualElement buttons = Ui.Box("summary-buttons", go);
            if (home != null) buttons.Add(Ui.Button(Strings.Get("home"), "btn-secondary", home));
            // On a low screen only the middle scrolls: the result and the buttons always stay in view.
            ScrollView body = Ui.Scroll(Ui.Box("summary-parts", Table(deal, ownSide, names),
                Ui.Box("summary-side", LeadBar(lead, names), Shuffle((game as RemoteGame)?.Shuffle ?? ShuffleCheck.Unknown))));
            body.RemoveFromClassList("grow");
            body.AddToClassList("sheet-body");
            return Ui.Box("overlay", Ui.Box("panel summary", Ui.Text(Strings.Get("dealNumber", deal.Number), "caption center"), Ui.Text(title, "title-small"), body, buttons));
        }

        public static string[] Names(IReadOnlyList<SeatConfig> seats, int ownSide, bool viewed)
        {
            bool two = seats.Count == 2;
            if (!viewed) return new[] { two ? seats[ownSide].Name : Strings.Get("teamNumber", ownSide + 1), two ? seats[1 - ownSide].Name : Strings.Get("teamNumber", 2 - ownSide) };
            return new[] { Strings.Get(two ? "you" : "yourTeam"), two ? seats[1 - ownSide].Name : Strings.Get("theirTeam") };
        }

        public static VisualElement Table(DealScore deal, int ownSide, string[] names)
        {
            VisualElement table = Ui.Box("sums");
            void Row(string label, Func<int, string> value, string classes = "") => table.Add(Ui.Box("sum-row " + classes,
                Ui.Text(label, "sum-label"), Ui.Text(value(ownSide), "sum-value"), Ui.Text(value(1 - ownSide), "sum-value sum-theirs")));
            table.Add(Ui.Box("sum-row", Ui.Text(string.Empty, "sum-label"),
                Ui.Box("sum-head", new TeamMark(true), Ui.Text(names[0], "caption clip")), Ui.Box("sum-head", new TeamMark(false), Ui.Text(names[1], "caption clip"))));
            Row(Strings.Get("cardPoints"), side => deal.CardPoints[side].ToString());
            Row(Strings.Get("seepBonus"), side => deal.Seeps[side] == 0 ? "0" : $"+{deal.Bonus[side]} ({deal.Seeps[side]})");
            Row(Strings.Get("total"), side => deal.Total(side).ToString(), "sum-total");
            return table;
        }

        /// <summary>How far the leading side is on its way to 100.</summary>
        public static VisualElement LeadBar(int lead, string[] names)
        {
            VisualElement own = Ui.Box("lead-fill lead-own"), theirs = Ui.Box("lead-fill lead-theirs");
            own.style.width = Length.Percent(Mathf.Clamp(lead, 0, MatchEngine.WinningLead));
            theirs.style.width = Length.Percent(Mathf.Clamp(-lead, 0, MatchEngine.WinningLead));
            string text = lead == 0 ? Strings.Get("leadLevel") : Strings.Get("leadBy", names[lead > 0 ? 0 : 1], Math.Abs(lead));
            return Ui.Box("lead", Ui.Text(text, "body center"), Ui.Box("lead-bar", Ui.Box("lead-half lead-left", theirs), Ui.Box("lead-half", own)));
        }

        /// <summary>Online: whether the deck was the one the server had fixed beforehand.</summary>
        public static VisualElement Shuffle(ShuffleCheck check)
        {
            if (check == ShuffleCheck.Unknown) return Ui.Box("hidden");
            bool fair = check == ShuffleCheck.Fair;
            return Ui.Box("shuffle", new Icon(Glyph.Shield, "icon icon-small", fair ? Palette.Gold : Palette.Danger), Ui.Text(Strings.Get(fair ? "shuffleFair" : "shuffleBroken"), "caption"));
        }
    }

    /// <summary>The end of an online match, kept because the server's room goes on.</summary>
    internal sealed class OnlineResult
    {
        public OnlineResult(RemoteGame game, OnlineClient online)
        {
            (Change, Shuffle, Settings) = (game.CoinChange, game.Shuffle, game.State.Settings);
            (Entry, IsQuick) = (online.Room?.Entry ?? 0, online.Room?.IsQuick ?? true);
        }

        /// <summary>Coins won or lost.</summary>
        public long? Change { get; }

        public ShuffleCheck Shuffle { get; }
        public MatchSettings Settings { get; }
        public int Entry { get; }
        public bool IsQuick { get; }
    }

    internal sealed class ResultScreen : OnlinePage
    {
        private readonly IReadOnlyList<SeatConfig> _seats;
        private readonly MatchResult _result;
        private readonly MatchSettings _settings;
        private readonly TimeSpan _duration;
        private readonly int _viewer;
        private readonly int _nextDealer;
        private readonly OnlineResult _online;
        private bool _left;

        /// <param name="viewer">The seat of the person looking, or -1 on a shared phone.</param>
        public ResultScreen(App app, IReadOnlyList<SeatConfig> seats, MatchResult result, MatchSettings settings, TimeSpan duration, int viewer, int nextDealer, OnlineResult online) : base(app)
        {
            (_seats, _result, _settings, _duration, _viewer, _nextDealer, _online) = (seats, result, settings, duration, viewer, nextDealer, online);
        }

        public override VisualElement Build()
        {
            int side = _viewer < 0 ? 0 : MatchSettings.SideOf(_viewer);
            string[] names = DealSummary.Names(_seats, side, _viewer >= 0);
            bool draw = _result.Winner == MatchResult.Draw, won = !draw && (_viewer < 0 || _result.Winner == side);
            string title = draw ? T("draw") : _viewer < 0 ? T("teamWins", names[_result.Winner == side ? 0 : 1]) : T(won ? "youWon" : "youLost");

            // The big news on the card table: who won, the points, and the coins that came back.
            VisualElement news = Ui.Box("result-table", new Felt(App.Data.Settings.Theme, App.Data.Settings.Look == Look.Light),
                new Icon(won ? Glyph.Trophy : Glyph.Flag, "icon icon-huge", won ? Palette.Gold : Palette.Lavender), Ui.Text(title, "title"));
            if (_result.Deals.Count == 1) news.Add(Ui.Box("result-score", Points(names[0], _result.Deals[0].Total(side), true), Ui.Text(":", "result-dots"), Points(names[1], _result.Deals[0].Total(1 - side), false)));
            if (HasReason) news.Add(Ui.Text(Reason(side, names), "body center result-why"));
            if (_online != null && Back > 0) news.Add(Ui.Coins("+" + Strings.Amount(Back), "coins result-prize"));
            VisualElement content = Ui.Box("result", news);
            VisualElement deals = Ui.Box("panel");
            if (_result.Deals.Count == 1) deals.Add(DealSummary.Table(_result.Deals[0], side, names));
            else foreach (DealScore deal in _result.Deals)
            {
                int lead = side == 0 ? deal.Lead : -deal.Lead;
                deals.Add(Ui.Box("sum-row", Ui.Text(T("dealNumber", deal.Number), "sum-label"), Ui.Text($"{deal.Total(side)} : {deal.Total(1 - side)}", "sum-value"), Ui.Text(lead > 0 ? "+" + lead : lead.ToString(), "sum-value")));
            }
            if (_result.Deals.Count > 0) content.Add(deals);
            if (_online != null && App.Online?.Account != null) content.Add(Coins());
            content.Add(DealSummary.Shuffle(_online?.Shuffle ?? ShuffleCheck.Unknown));
            content.Add(Ui.Text(T("playedTime", (int)_duration.TotalMinutes, _duration.Seconds.ToString("00")), "caption center"));

            VisualElement buttons = Ui.Box("stack");
            if (_online == null) buttons.Add(Ui.Button(T("playAgain"), "btn-primary btn-big", () => Leave(() => App.PlayAgain(_nextDealer))));
            else if (_online.IsQuick) buttons.Add(Ui.Button(_online.Entry == 0 ? T("playAgain") : T("playAgainFor", Strings.Amount(_online.Entry)), "btn-primary btn-big", PlayAgainOnline));
            else buttons.Add(Ui.Button(T("sameRoom"), "btn-primary btn-big", () => Leave(App.ShowOnline)));
            buttons.Add(Ui.Button(T("home"), "btn-secondary", OnBack));
            App.Sounds.Play(won || draw ? _online?.Change > 0 ? Sound.Coins : Sound.Win : Sound.Lose);
            VisualElement screen = Ui.Box("screen", Ui.Scroll(content), buttons);
            if (won && !App.Data.Settings.ReduceMotion) screen.Add(new Confetti());
            return screen;
        }

        public override void OnBack() => Leave(() =>
        {
            if (_online != null) Online.LeaveRoom();
            App.ShowHome();
        });

        /// <summary>After a plain single deal the points already say everything.</summary>
        private bool HasReason => _result.Deals.Count != 1 || _result.Reason == EndReason.Conceded || _result.Reason == EndReason.UnderNine;

        private long Back => (_online.Change ?? 0) + _online.Entry;

        private static VisualElement Points(string name, int points, bool own) =>
            Ui.Box("result-side", Ui.Box("center-row", new TeamMark(own), Ui.Text(name, "result-name clip")), Ui.Text(points.ToString(), "result-points " + (own ? "result-ours" : "result-theirs")));

        /// <summary>What the game cost and brought, and what the player has now.</summary>
        private VisualElement Coins()
        {
            long change = _online.Change ?? 0, back = Back;
            VisualElement panel = Ui.Box("panel");
            void Row(string label, string value, string classes = "") => panel.Add(Ui.Box("sum-row " + classes, Ui.Text(label, "sum-label"), Ui.Text(value, "sum-value")));
            if (_online.Entry > 0)
            {
                Row(T("coin_entry_fee"), "-" + Strings.Amount(_online.Entry));
                Row(T(_result.Winner == MatchResult.Draw ? "coin_refund" : "prize"), back > 0 ? "+" + Strings.Amount(back) : "0");
            }
            long now = App.Online.Account.Coins;
            Row(T("haveNow"), Strings.Amount(now), "sum-total");
            if (change != 0 && !App.Data.Settings.ReduceMotion)
            {
                // Counts from what the player had to what they have now.
                Label amount = panel.Q(className: "sum-total").Q<Label>(className: "sum-value");
                float start = Time.realtimeSinceStartup;
                const float seconds = 1.2f;
                amount.schedule.Execute(() => amount.text = Strings.Amount(now - (long)(change * Mathf.Pow(1 - Mathf.Clamp01((Time.realtimeSinceStartup - start) / seconds), 3)))).Every(33).Until(() => Time.realtimeSinceStartup - start > seconds + .1f);
            }
            return panel;
        }

        /// <summary>A table of strangers is for one match, so this looks for a new one with the same coins.</summary>
        private void PlayAgainOnline()
        {
            if (_left) return;
            Do(done => Online.Ask(new JsonObject { ["do"] = "leave" }, _ => Online.QuickPlay(_online.Settings, _online.Entry, done)), () => Leave(App.ShowOnline));
        }

        private string Reason(int side, string[] names)
        {
            string loser = names[_result.Winner == side ? 1 : 0];
            switch (_result.Reason)
            {
                case EndReason.Conceded: return T("reasonConceded", loser);
                case EndReason.UnderNine: return T("reasonUnderNine", loser);
                case EndReason.Lead: return T("reasonLead", names[_result.Winner == side ? 0 : 1], _result.FinalLead);
                default: return $"{_result.Deals[0].Total(side)} : {_result.Deals[0].Total(1 - side)}";
            }
        }

        /// <summary>A quick second tap must not start two games.</summary>
        private void Leave(Action next)
        {
            if (_left) return;
            _left = true;
            next();
        }
    }
}
