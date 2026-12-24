namespace Seep.Core.Table
{
    /// <summary>Why a command was refused (game-rules.md section 9).</summary>
    public enum MoveError
    {
        None,
        WrongPhase,
        NotYourTurn,
        Busy,
        CardNotInHand,
        CardNotOnTable,
        NoSuchHouse,
        BidNotAllowed,
        MustUseBid,
        MustPickUp,
        LeftBehind,
        WrongTotal,
        HouseValue,
        NeedCard,
        KeepCard,
        OwnHouse,
        PakkaHouse,
        HouseLimit,
    }
}
