using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public interface IEquipmentForgingDomainService
{
    ValueTask<EquipmentForgingResult> ForgeAsync(SelectedSessionIdentity session,
        BusinessSlot targetSlot, int expectedTargetItemId, BusinessSlot materialSlot,
        IEffectFootprintRecorder footprint, CancellationToken ct, EquipmentForgingMode mode = EquipmentForgingMode.Ordinary);
}

/// <summary>Draws from the probability or weighted level range of a forging attempt.</summary>
public interface IEquipmentForgingRollSource
{
    int Next(int exclusiveUpperBound);
}
