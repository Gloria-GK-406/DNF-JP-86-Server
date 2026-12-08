namespace Dfo.Server.Data.Events;

public static class SnorkelingContent
{
    public const int EventId = 2361;
    public const int NpcId = 20184;
    public const int ShopId = 1293;
    public const string SharkRegularMapPath = "Common/(R)Gate_Seria.map";
    public const string SharkAlternateMapPath = "Common/(F)Gate_Seria.map";
    public const int SharkX = 205;
    public const int SharkY = 339;
    public const int UpgradeTicket = 490002425;
    public const int ChanceTicketPrice = 3;
    public const int MilestoneItem = 490002424;
    public const int Milestone = 10;
    public const int MaxDives = 6;
    public const int MaxEquipmentLevel = 4;

    public static int ChanceTicket(int phase) => 490002339 + phase;
    public static bool IsChanceTicket(int itemId) => itemId is >= 490002340 and <= 490002342;
    public static int Coral(int phase) => phase switch
    {
        1 => 490002343,
        2 => 490002345,
        3 => 490002344,
        _ => throw new ArgumentOutOfRangeException(nameof(phase)),
    };
}

public sealed record SnorkelingProgress(long GameDay, int DivesToday, int RecommendedClears,
    bool TicketUsed, int TotalDives, int EquipmentLevel)
{
    public int Remaining => Math.Clamp(2 + RecommendedClears / 2 + (TicketUsed ? 1 : 0) - DivesToday, 0, SnorkelingContent.MaxDives);

    public SnorkelingProgress ForDay(long gameDay) => GameDay == gameDay ? this
        : this with { GameDay = gameDay, DivesToday = 0, RecommendedClears = 0, TicketUsed = false };
}

public enum SnorkelingCatch { Coral, FirstFish, SecondFish, ThirdFish, FourthFish }

public sealed record SnorkelingResult(SnorkelingProgress State, SnorkelingCatch Catch);
