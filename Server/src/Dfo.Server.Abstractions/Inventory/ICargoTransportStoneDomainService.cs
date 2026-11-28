using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public enum CargoTransportRefusal
{
    InvalidRequest, Unavailable, TargetMissing, TargetLocked, CargoDisabled, CargoFull,
    StoneUnavailable, UnsupportedMaterials
}

public sealed class CargoTransportRejectedException(CargoTransportRefusal reason) : Exception(reason.ToString())
{
    public CargoTransportRefusal Reason { get; } = reason;
}

public sealed record CargoTransportReceipt(BusinessSlot StoneSlot, ItemSnapshot? RemainingStone,
    BusinessSlot SourceSlot, int DestinationIndex, ItemSnapshot? StoredEquipment,
    IReadOnlyList<CharacterPetRuntimeState>? Pets, DateTimeOffset SettledAt);

public interface ICargoTransportStoneDomainService
{
    ValueTask<CargoTransportReceipt> TransferAsync(SelectedSessionIdentity session, BusinessSlot stoneSlot,
        BusinessSlot targetSlot, uint targetRosterPosition, IEffectFootprintRecorder footprint, CancellationToken ct);
}
