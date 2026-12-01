using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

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

        return await IsPresentAsync(area, npcId, gifts.SharedNpcIds, ct).ConfigureAwait(false)
            ? new(gifts.ItemCount, gifts.DailyLimit, cap, range)
            : null;
    }

    public async ValueTask<bool> CanDyeAsync(TownAreaKey area, int npcId, int level, int points,
        IReadOnlyList<NpcDyeColor> colors, CancellationToken ct)
    {
        var rules = content.Gifts();
        if (rules is null || level < rules.MinimumLevel
            || !rules.DyeUnlockPoints.TryGetValue(npcId, out var unlockPoints) || points < unlockPoints
            || colors.Count is < 1 or > NpcDyeColor.PartCount)
            return false;

        var parts = 0;
        foreach (var color in colors)
        {
            if (color.Part >= NpcDyeColor.PartCount || !rules.DyePaletteIds.Contains(color.Palette))
                return false;
            var part = 1 << color.Part;
            if ((parts & part) != 0) return false;
            parts |= part;
        }

        return await IsPresentAsync(area, npcId, rules.SharedNpcIds, ct).ConfigureAwait(false);
    }

    private async ValueTask<bool> IsPresentAsync(TownAreaKey area, int npcId,
        IReadOnlyDictionary<int, int> sharing, CancellationToken ct)
    {
        var location = await towns.GetAsync(area.TownId, ct).ConfigureAwait(false);
        if (location?.AreaAt(area.AreaId) is not { } definition) return false;
        var npcIds = await towns.GetNpcIdsAsync(definition.MapPath, ct).ConfigureAwait(false);
        return npcIds.Any(id => id == npcId || sharing.GetValueOrDefault(id) == npcId);
    }
}
