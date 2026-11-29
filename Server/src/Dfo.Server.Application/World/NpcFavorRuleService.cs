using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed record NpcGiftRule(int ItemCount, byte DailyLimit, int MaximumPoints, NpcGiftPointRange Gain)
{
    public ushort RollIncrease(int points, int seed) =>
        (ushort)Math.Min(MaximumPoints - points, new Random(seed).Next(Gain.Minimum, Gain.Maximum + 1));
}

internal sealed class NpcFavorRuleService(INpcFavorDefinitionSource content, ITownDefinitionSource towns)
{
    public int PointCap(int npcId) => content.Gifts()?.PointCaps.GetValueOrDefault(npcId) ?? 0;

    public async ValueTask<NpcGiftRule?> FindGiftAsync(TownAreaKey area, int npcId, int level, int itemId, CancellationToken ct)
    {
        var gifts = content.Gifts();
        if (gifts is null || level < gifts.MinimumLevel || !gifts.PointCaps.TryGetValue(npcId, out var cap)
            || !gifts.Gifts.TryGetValue(itemId, out var range))
            return null;

        var location = await towns.GetAsync(area.TownId, ct).ConfigureAwait(false);
        if (location?.AreaAt(area.AreaId) is not { } definition) return null;
        var npcIds = await towns.GetNpcIdsAsync(definition.MapPath, ct).ConfigureAwait(false);
        return npcIds.Any(id => id == npcId || gifts.SharedNpcIds.GetValueOrDefault(id) == npcId)
            ? new(gifts.ItemCount, gifts.DailyLimit, cap, range)
            : null;
    }
}
