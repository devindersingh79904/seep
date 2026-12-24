using System;
using System.Collections.Generic;
using System.Linq;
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
            VisualElement panel = Ui.Box("panel summary", Ui.Text(Strings.Get("dealNumber", deal.Number), "caption center"), Ui.Text(title, "title-small"),
                Table(deal, ownSide, names), LeadBar(lead, names), Shuffle((game as RemoteGame)?.Shuffle ?? ShuffleCheck.Unknown), go);
            if (home != null) panel.Add(Ui.Button(Strings.Get("home"), "btn-secondary", home));
            return Ui.Box("overlay", panel);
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

    internal sealed class ResultScreen : AppScreen
    {
        private readonly IReadOnlyList<SeatConfig> _seats;
        private readonly MatchResult _result;
        private readonly MatchSettings _settings;
        private readonly TimeSpan _duration;
        private readonly int _viewer;
        private readonly int _nextDealer;
        private readonly long? _coins;
        private readonly ShuffleCheck _shuffle;
        private bool _left;

        /// <param name="viewer">The seat of the person looking, or -1 on a shared phone.</param>
        /// <param name="coins">Online: coins won or lost.</param>
        public ResultScreen(App app, IReadOnlyList<SeatConfig> seats, MatchResult result, MatchSettings settings, TimeSpan duration, int viewer, int nextDealer, long? coins, ShuffleCheck shuffle) : base(app)
        {
            (_seats, _result, _settings, _duration, _viewer, _nextDealer, _coins, _shuffle) = (seats, result, settings, duration, viewer, nextDealer, coins, shuffle);
        }

        public override VisualElement Build()
        {
            int side = _viewer < 0 ? 0 : MatchSettings.SideOf(_viewer);
            string[] names = DealSummary.Names(_seats, side, _viewer >= 0);
            bool draw = _result.Winner == MatchResult.Draw, won = !draw && (_viewer < 0 || _result.Winner == side);
            string title = draw ? T("draw") : _viewer < 0 ? T("teamWins", names[_result.Winner == side ? 0 : 1]) : T(won ? "youWon" : "youLost");

            VisualElement content = Ui.Box("result",
                Ui.Box("center-row", new Icon(won ? Glyph.Trophy : Glyph.Flag, "icon icon-huge", won ? Palette.Gold : Palette.Lavender)),
                Ui.Text(title, "title"), Ui.Text(Reason(side, names), "body center gap"));
            if (_coins.HasValue && App.Online?.Account != null)
            {
                string change = _coins > 0 ? "+" + Strings.Amount(_coins.Value) : Strings.Amount(_coins.Value);
                content.Add(Ui.Box("panel coin-result", Ui.Coins(change, "coins coins-big " + (_coins < 0 ? "coins-lost" : string.Empty)), Ui.Text(T("balance", Strings.Amount(App.Online.Account.Coins)), "body center")));
            }
            VisualElement deals = Ui.Box("panel");
            if (_result.Deals.Count == 1) deals.Add(DealSummary.Table(_result.Deals[0], side, names));
            else foreach (DealScore deal in _result.Deals)
            {
                int lead = side == 0 ? deal.Lead : -deal.Lead;
                deals.Add(Ui.Box("sum-row", Ui.Text(T("dealNumber", deal.Number), "sum-label"), Ui.Text($"{deal.Total(side)} : {deal.Total(1 - side)}", "sum-value"), Ui.Text(lead > 0 ? "+" + lead : lead.ToString(), "sum-value")));
            }
            if (_result.Deals.Count > 0) content.Add(deals);
            content.Add(DealSummary.Shuffle(_shuffle));
            content.Add(Ui.Text(T("playedTime", (int)_duration.TotalMinutes, _duration.Seconds.ToString("00")), "caption center"));

            VisualElement buttons = Ui.Box("stack");
            if (_coins.HasValue) buttons.Add(Ui.Button(T("toRoom"), "btn-primary btn-big", () => Leave(App.ShowOnline)));
            else
            {
                buttons.Add(Ui.Button(T("playAgain"), "btn-primary btn-big", () => Leave(() => App.PlayAgain(_nextDealer))));
                buttons.Add(Ui.Button(T("home"), "btn-secondary", () => Leave(App.ShowHome)));
            }
            App.Sounds.Play(won || draw ? _coins > 0 ? Sound.Coins : Sound.Win : Sound.Lose);
            VisualElement screen = Ui.Box("screen", Ui.Scroll(content), buttons);
            if (won && !App.Data.Settings.ReduceMotion) screen.Add(new Confetti());
            return screen;
        }

        public override void OnBack() => Leave(_coins.HasValue ? (Action)App.ShowOnline : App.ShowHome);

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
