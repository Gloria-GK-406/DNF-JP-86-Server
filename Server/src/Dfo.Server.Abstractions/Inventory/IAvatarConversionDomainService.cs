using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public interface IAvatarConversionDomainService
{
    ValueTask<AvatarConversionResult> ConvertAsync(SelectedSessionIdentity session, AvatarConversionInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}
