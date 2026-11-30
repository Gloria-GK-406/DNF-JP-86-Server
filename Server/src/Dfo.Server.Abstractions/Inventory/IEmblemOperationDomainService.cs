using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public interface IEmblemOperationDomainService
{
    ValueTask<EmblemOperationResult> CompoundAsync(SelectedSessionIdentity session,
        IReadOnlyList<EmblemMaterial> inputs, IEffectFootprintRecorder footprint, CancellationToken ct);

    ValueTask<EmblemOperationResult> CollectAsync(SelectedSessionIdentity session,
        EmblemCollectionInput input, IEffectFootprintRecorder footprint, CancellationToken ct);
}
