using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class MoroLaboratoryTownNpcDomainService(bool enabled, IEventManagementDomainService events,
    TimeProvider clock) : IMoroLaboratoryTownNpcDomainService
{
    public async ValueTask<TownNpcDisplay?> ReadDisplayAsync(byte townId, byte areaId, DateTimeOffset? at,
        CancellationToken ct)
    {
        if (!enabled || MoroLaboratoryRuleService.EntranceNpcAt(townId, areaId) is not { } placement)
            return null;
        var visible = await events.IsOpenAsync<MoroLaboratoryEvent>(at ?? clock.GetUtcNow(), ct).ConfigureAwait(false);
        return new(placement, visible);
    }
}
