using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

/// <summary>
/// The season's Phantom Anvil weapon is reinforced only at the event NPC, with hammers and the event's own tiers. The
/// native window sends that request through the ordinary reinforcement message, so the anvil settles it here.
/// </summary>
internal sealed class PhantomAnvilReinforcement(IPhantomAnvilDomainService anvil, IBusinessInventorySlotDomainService slots,
    ICharacterDomainService characters, TimeProvider clock) : IEquipmentReinforcementParticipant
{
    public async ValueTask<EquipmentReinforcementResult?> SettleOwnAsync(EquipmentReinforcementAttempt attempt,
        CancellationToken ct)
    {
        var session = attempt.Session;
        if (!await anvil.OwnsWeaponAsync(session.AccountId, attempt.TargetItem.ItemUid, ct).ConfigureAwait(false))
            return null;
        if (attempt is not { Kind: EquipmentUpgradeKind.Reinforcement, Protection: null, Material: { } material })
            return new(EquipmentReinforcementRejection.CannotReinforce);

        var oldLevel = attempt.TargetItem.ReinforcementLevel;
        var result = await anvil.ReinforceAtNpcAsync(session, attempt.Target, material, oldLevel, ct).ConfigureAwait(false);
        if (result.Equipment is not { } changed || result.Debits is not { Count: 1 } debits)
            return new(result.Outcome == PhantomAnvilOutcome.InsufficientHammers
                ? EquipmentReinforcementRejection.InsufficientMaterial : EquipmentReinforcementRejection.CannotReinforce);
        var after = clock.GetUtcNow();
        var bound = slots.Find(session.CharacterId, material);
        var remaining = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        return new(EquipmentReinforcementRejection.None, new(session, attempt.Target, material, null, oldLevel,
            checked((byte)result.Level), result.Outcome == PhantomAnvilOutcome.Succeeded
                ? EquipmentReinforcementOutcome.Succeeded : EquipmentReinforcementOutcome.Downgraded,
            debits[0].Remaining?.Value ?? 0, await characters.Get(session.CharacterId).GoldAsync(ct).ConfigureAwait(false),
            [new(attempt.Target, changed), new(material, remaining?.Snapshot)], [], after)
        {
            Mode = EquipmentReinforcementMode.PhantomAnvil,
        });
    }
}
