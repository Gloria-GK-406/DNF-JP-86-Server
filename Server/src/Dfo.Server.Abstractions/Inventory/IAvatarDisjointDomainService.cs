using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public interface IAvatarDisjointDomainService
{
    ValueTask<AvatarDisjointResult> DisjointAsync(SelectedSessionIdentity session, BusinessSlot source,
        int expectedItemId, IEffectFootprintRecorder footprint, CancellationToken ct);
}
