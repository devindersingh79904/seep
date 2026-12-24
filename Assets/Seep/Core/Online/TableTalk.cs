namespace Seep.Core.Online
{
    /// <summary>
    /// The only messages players can send. There is no free text, and nothing here talks about cards or moves, so a partner
    /// cannot be told what to do.
    /// </summary>
    public enum TableTalk { Hello, GoodLuck, WellPlayed, NiceSeep, Thanks, SlowNetwork, GoodGame, PlayAgain }

    public enum ReportReason { Name, Messages, Cheating, LeavesGames }
}
