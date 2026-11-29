namespace Dfo.Server.Abstractions.Content;

public sealed record NpcGiftPointRange(int Minimum, int Maximum);

public sealed record NpcFavorGiftContent(int MinimumLevel, int ItemCount, byte DailyLimit,
    IReadOnlyDictionary<int, NpcGiftPointRange> Gifts, IReadOnlyDictionary<int, int> PointCaps,
    IReadOnlyDictionary<int, int> SharedNpcIds);

public interface INpcFavorDefinitionSource
{
    NpcFavorGiftContent? Gifts();
}
