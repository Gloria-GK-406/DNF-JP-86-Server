namespace Dfo.Server.Abstractions.Content;

public sealed record NpcGiftPointRange(int Minimum, int Maximum);

public sealed record NpcFavorGiftContent(int MinimumLevel, int ItemCount, byte DailyLimit,
    IReadOnlyDictionary<int, NpcGiftPointRange> Gifts, IReadOnlyDictionary<int, int> PointCaps,
    IReadOnlyDictionary<int, int> SharedNpcIds)
{
    public IReadOnlyDictionary<int, int> DyeUnlockPoints { get; init; } = new Dictionary<int, int>();
    public IReadOnlySet<byte> DyePaletteIds { get; init; } = new HashSet<byte>();
}

public interface INpcFavorDefinitionSource
{
    NpcFavorGiftContent? Gifts();
}
