using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Data.Marriage;

namespace Dfo.Server.Application.Marriage;

internal sealed class MarriageChurchRuleService(IMarriageCeremonyContentSource ceremony,
    ITownDefinitionSource towns) : IMarriageChurchRuleService
{
    private static bool IsChurch(TownAreaDefinition area) =>
        area.MapPath.Replace('\\', '/').EndsWith("church/church.map", StringComparison.OrdinalIgnoreCase);

    public async ValueTask<bool> IsChurchAsync(byte townId, byte areaId, CancellationToken ct) =>
        (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is { } area && IsChurch(area);

    public async ValueTask<bool> IsWeddingPriestAreaAsync(byte townId, byte areaId, CancellationToken ct) =>
        (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is { } area
        && (await towns.GetNpcIdsAsync(area.MapPath, ct).ConfigureAwait(false)).Contains(20013);

    public TimeSpan PreparationTime(int waitIndex)
    {
        var values = ceremony.Load().WaitDurations;
        if (waitIndex < 0 || waitIndex >= values.Count) throw new ArgumentOutOfRangeException(nameof(waitIndex));
        return TimeSpan.FromSeconds(values[waitIndex]);
    }

    public MarriageWeddingRules WeddingRules(int tier)
    {
        var content = ceremony.Load();
        var rule = content.Tiers.Single(x => x.Tier == tier);
        return new(rule.Gold, rule.OpaqueValue, rule.GiftItemId, content.GiftMinimum, content.GiftMaximum, content.GiftChargePercent)
        { CeremonyPositions = content.CeremonyPositions, InvitationCutoffSeconds = content.InvitationCutoffSeconds, GuestRewards = content.GuestRewards.Where(x => x.Tier == tier).ToArray() };
    }

    public async ValueTask<IReadOnlyList<MarriageChurchLocation>> LocationsAsync(byte townId, CancellationToken ct)
    {
        // A21 RVA008936A0 and RVA0089460A recognize churches only in town2, area12..62.
        if (townId != 2 || await towns.GetAsync(townId, ct).ConfigureAwait(false) is not { } town) return [];
        var result = new List<MarriageChurchLocation>();
        foreach (var area in town.Areas.Where(x => IsChurch(x) && x.AreaId is >= 12 and <= 62))
        {
            var geometry = await towns.GetMapGeometryAsync(area.MapPath, ct).ConfigureAwait(false);
            if (geometry?.WalkableAreas.FirstOrDefault() is not { Width: > 0, Height: > 0 } bounds) continue;
            result.Add(new(townId, checked((byte)area.AreaId),
                checked((short)bounds.CenterX), checked((short)bounds.CenterY)));
        }
        return result.OrderBy(x => x.AreaId).ToArray();
    }
}
