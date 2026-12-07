using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportTownNpcRuleService(ITownDefinitionSource towns)
{
    public async ValueTask<bool> CanPlaceGuideAsync(CancellationToken ct)
    {
        var guide = GrowthSupportEvent.Guide;
        var town = await towns.GetAsync(guide.TownId, ct).ConfigureAwait(false);
        return town?.AreaAt(guide.AreaId) is { } plaza
            && !(await towns.GetNpcIdsAsync(plaza.MapPath, ct).ConfigureAwait(false)).Contains(guide.Position.NpcId);
    }
}
