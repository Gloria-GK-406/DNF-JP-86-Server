using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public interface IEquipmentReinforcementDomainService
{
    ValueTask<EquipmentReinforcementResult> ReinforceAsync(
        SelectedSessionIdentity session,
        BusinessSlot targetSlot,
        int expectedItemId,
        BusinessSlot? materialSlot,
        BusinessSlot? protectionSlot,
        IEffectFootprintRecorder footprint, CancellationToken cancellationToken,
        EquipmentUpgradeKind kind = EquipmentUpgradeKind.Reinforcement,
        ReinforcementContribution contribution = default);
}

/// <summary>Provides a bounded draw so every outcome can be verified deterministically.</summary>
public interface IEquipmentReinforcementRollSource
{
    int Next(int exclusiveUpperBound);
}

/// <summary>One reinforcement request, as the trunk has checked it, offered to the registered participants.</summary>
/// <param name="TargetItem">The target as read before anything was spent.</param>
public sealed record EquipmentReinforcementAttempt(SelectedSessionIdentity Session, BusinessSlot Target,
    ItemSnapshot TargetItem, BusinessSlot? Material, BusinessSlot? Protection, EquipmentUpgradeKind Kind);

/// <summary>
/// Rules an activity joins into equipment reinforcement, in the reinforcement's own transaction. The trunk asks
/// every participant in registration order; the defaults leave the attempt to the shared rules.
/// </summary>
public interface IEquipmentReinforcementParticipant
{
    /// <summary>
    /// Settles the attempt on the activity's own rules when the target belongs to them, or returns null to leave it
    /// to the shared rules. The first participant that settles it decides the result; nothing else is asked.
    /// </summary>
    ValueTask<EquipmentReinforcementResult?> SettleOwnAsync(EquipmentReinforcementAttempt attempt, CancellationToken ct) =>
        ValueTask.FromResult<EquipmentReinforcementResult?>(null);

    /// <summary>Whether this material may reinforce the target; false rejects the attempt before anything is quoted.</summary>
    ValueTask<bool> AcceptsMaterialAsync(EquipmentReinforcementAttempt attempt, ItemSnapshot material, DateTimeOffset at,
        CancellationToken ct) => ValueTask.FromResult(true);
}
