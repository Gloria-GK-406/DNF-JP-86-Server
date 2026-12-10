using System.Collections.Immutable;

namespace Dfo.Server.Data.Events;

public sealed record DiceBoardProgress(int GameDay, int Position, int Laps, int UsedRolls, long Turn, string? BonusSession);

public enum DiceBoardAction { Show, Roll, NativeRoll, Leave, Help }

public enum DiceBoardStatus { Ready, Closed, TownOnly, StaleTurn, NoRolls, Rolled, Left, Help }

public enum DiceBoardTile { Start, Ordinary, Gold, ExtraRoll, KakunRequest }

public static class DiceBoardLayout
{
    public const int FlowerShopPosition = 21;

    public static ImmutableArray<DiceBoardTile> Tiles { get; } =
    [
        DiceBoardTile.Start, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Gold,
        DiceBoardTile.KakunRequest, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.ExtraRoll,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.KakunRequest, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
        DiceBoardTile.Ordinary, DiceBoardTile.Gold, DiceBoardTile.Ordinary, DiceBoardTile.Ordinary,
    ];
}

public sealed record DiceBoardView(int Position, int Laps, int Rolls, bool Bonus, string TurnCode, int Allowance);

public sealed record DiceBoardRoll(int First, int Second, DiceBoardTile Tile, bool CompletedLap, int MailedGold);

public sealed record DiceBoardResult(DiceBoardStatus Status, DiceBoardView? View = null, DiceBoardRoll? Roll = null);
