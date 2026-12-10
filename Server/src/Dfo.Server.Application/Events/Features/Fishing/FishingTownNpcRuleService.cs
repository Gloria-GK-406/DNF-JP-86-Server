using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed record FishingTownNpcOptions(bool Enabled);

internal sealed class FishingTownNpcRuleService(ITownDefinitionSource towns, FishingTownNpcOptions options)
{
    internal const int VisibilityEventId = 2155;
    private const int PondNpcId = 20205;

    internal bool Enabled => options.Enabled;

    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!Enabled || (townId, areaId) != (2, 2)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(PondNpcId))
                return null;
        }

        return new(townId, areaId, new(2050, 240) { NpcId = PondNpcId }, FacesLeft: false);
    }
}
