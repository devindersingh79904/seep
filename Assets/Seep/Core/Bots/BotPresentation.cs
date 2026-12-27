using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Randomness;

namespace Seep.Core.Bots
{
    public enum Reaction { None, Happy, Shocked, Sad }

    /// <summary>Picks reaction-only faces (no chat) from public events.</summary>
    public static class BotReactions
    {
        private const int BigCapturePoints = 12;

        /// <param name="before">The table before the event, to see whose house was taken.</param>
        public static Reaction For(GameEvent e, Table.TableState before, int botSeat)
        {
            bool sameSide = MatchSettings.SideOf(e.Seat) == MatchSettings.SideOf(botSeat);
            switch (e.Kind)
            {
                case GameEventKind.Seep when e.Value > 0: return sameSide ? Reaction.Happy : Reaction.Shocked;
                case GameEventKind.Captured when !sameSide && before.HouseOf(e.Move.Card.Value)?.IsOwnedBy(botSeat) == true: return Reaction.Sad;
                case GameEventKind.Captured when e.Seat == botSeat && e.Cards.Sum(c => c.Points) >= BigCapturePoints: return Reaction.Happy;
                case GameEventKind.HouseRaised when !sameSide && before.HouseOf(e.Move.RaisedFrom)?.IsOwnedBy(botSeat) == true: return Reaction.Sad;
                default: return Reaction.None;
            }
        }
    }

    /// <summary>What a bot may say. It only comments on what everybody saw, never on cards in a hand.</summary>
    public static class BotTalk
    {
        /// <summary>Null when the bot has nothing to say.</summary>
        public static TableTalk? For(GameEvent e, Table.TableState before, int botSeat)
        {
            bool sameSide = MatchSettings.SideOf(e.Seat) == MatchSettings.SideOf(botSeat);
            switch (e.Kind)
            {
                case GameEventKind.Seep when e.Value > 0: return e.Seat == botSeat ? TableTalk.Sweep : sameSide ? TableTalk.WellPlayed : (TableTalk?)null;
                case GameEventKind.Captured when !sameSide && before.HouseOf(e.Move.Card.Value)?.IsOwnedBy(botSeat) == true: return TableTalk.MyHouse;
                case GameEventKind.HouseCemented when sameSide && e.Seat != botSeat: return TableTalk.NiceHouse;
                default: return null;
            }
        }
    }

    /// <summary>Think time in milliseconds before a bot acts.</summary>
    public static class BotPacing
    {
        public const int MinDelayMs = 700;
        public const int MaxDelayMs = 1200;
        public const int OnlyMoveDelayMs = 400;

        public static int DelayMs(int choices, IRandomSource rng, bool fast)
        {
            int delay = choices <= 1 ? OnlyMoveDelayMs : MinDelayMs + rng.NextNonNegativeBelow(MaxDelayMs - MinDelayMs + 1);
            return fast ? delay / 2 : delay;
        }
    }
}
