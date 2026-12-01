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
}
