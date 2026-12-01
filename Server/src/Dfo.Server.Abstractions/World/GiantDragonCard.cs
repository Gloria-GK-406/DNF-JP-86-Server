namespace Dfo.Server.Abstractions.World;

public sealed record GiantDragonCard(int Id, int Weight)
{
    public static int TargetOf(int id) => id switch
    {
        110 or 111 => 3200,
        112 or 113 => 3201,
        114 or 115 => 3202,
        _ => 0,
    };

    public static int BonusPercent(int id) => id switch
    {
        110 => 50,
        111 or 112 or 114 => 100,
        113 or 115 => 200,
        _ => 0,
    };
}
