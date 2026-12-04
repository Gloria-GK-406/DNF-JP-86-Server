using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class MoroLaboratoryTownNpcDomainService(bool enabled, IEventManagementDomainService events,
    TimeProvider clock) : IMoroLaboratoryTownNpcDomainService
{
    public async ValueTask<bool?> VisibilityAsync(byte townId, byte areaId, DateTimeOffset? at, CancellationToken ct)
    {
        if (!enabled || townId != 2 || areaId != 0) return null;
        return await events.IsOpenAsync<MoroLaboratoryEvent>(at ?? clock.GetUtcNow(), ct).ConfigureAwait(false);
    }
}
