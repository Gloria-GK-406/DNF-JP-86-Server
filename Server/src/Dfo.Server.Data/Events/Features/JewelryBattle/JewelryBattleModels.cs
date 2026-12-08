using Dfo.Server.Data.World;

namespace Dfo.Server.Data.Events;

public sealed record JewelryBattleRun(Guid Id, SelectedSessionIdentity Session, DateTimeOffset StartedAt, uint Score);

public sealed record JewelryBattleProgress(DateOnly? AdmissionDay = null, int UsedToday = 0, int Completed = 0,
    DateOnly? TicketDay = null, JewelryBattleRun? Run = null);

public sealed record JewelryBattleView(int Completed, int UsedToday, bool ResetRun = false)
{
    public const int EventId = 2380;
    public const int FragmentItemId = 490003589;
}

public enum JewelryBattleStartStatus : byte
{
    Started = 0,
    MissingTicket = 0x11,
    DailyLimit = 0x12,
    Unavailable = 0x13,
}
