using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public sealed record EquipmentSynthesizerInput(BusinessSlot Synthesizer, BusinessSlot First, BusinessSlot Second, byte Mode);

public sealed record EquipmentSynthesizerReceipt(BusinessSlot Result, ItemSnapshot Item,
    IReadOnlyList<InventorySlotEffectChange> Changes, DateTimeOffset SettledAt);

public interface IEquipmentSynthesizerDomainService
{
    ValueTask<EquipmentSynthesizerReceipt> CompoundAsync(SelectedSessionIdentity session, EquipmentSynthesizerInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}
