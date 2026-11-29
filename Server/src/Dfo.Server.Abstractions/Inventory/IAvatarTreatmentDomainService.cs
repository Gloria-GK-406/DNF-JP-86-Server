using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public sealed record AvatarOptionSelection(int SourceItemId, int TargetItemId, byte Option);
public sealed record AvatarTreatmentInput(BusinessSlot Source, BusinessSlot Target, AvatarOptionSelection? Selection);
public enum AvatarTreatmentRejection { None, InvalidRequest, ItemUnavailable, NotApplicable, MaterialUnavailable, StorageFailure }
public sealed record AvatarTreatmentReceipt(SelectedSessionIdentity Session, AvatarTreatmentInput Input,
    ItemSnapshot Target, IReadOnlyList<MaterialDebit> Debits, DateTimeOffset At);
public sealed record AvatarTreatmentResult(AvatarTreatmentRejection Rejection, AvatarTreatmentReceipt? Receipt = null);

public interface IAvatarTreatmentDomainService
{
    ValueTask<AvatarTreatmentResult> ApplyAsync(SelectedSessionIdentity session, AvatarTreatmentInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}
