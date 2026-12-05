using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinTownNpcRuleService(ITownDefinitionSource towns)
{
    public async ValueTask<IReadOnlyList<TownNpcPlacement>> DynamicPlacementsAsync(CancellationToken ct)
    {
        var town = await towns.GetAsync(HugePumpkinEvent.PlazaTown, ct).ConfigureAwait(false);
        if (town?.AreaAt(HugePumpkinEvent.PlazaArea) is not { } plaza)
            return [];

        // Underfoot's plaza has a single map script. GetNpcIdsAsync also follows map imports.
        var staticNpcs = await towns.GetNpcIdsAsync(plaza.MapPath, ct).ConfigureAwait(false);
        return HugePumpkinEvent.TownNpcs.Where(npc => !staticNpcs.Contains(npc.Position.NpcId)).ToArray();
    }
}
