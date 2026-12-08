using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.ServerBroadcast;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentReinforcementDomainService(
    ISelectedSessionDomainService sessions,
    IBusinessInventorySlotDomainService slots,
    IEquipmentDomainService equipments,
    IEquipmentUpgradeRuleService rules,
    IEquipmentEffectPlanRuleService plans,
    IApplyEffectsDomainService effects,
    IInventoryEffectPreflightDomainService preflight,
    ICharacterDomainService characters, ICharacterItemUseDomainService itemUse,
    IEquipmentReinforcementRollSource rolls,
    IPhantomAnvilDomainService phantomAnvil,
    IEventService events,
    IGrowthEquipmentDomainService growthEquipment,
    TimeProvider timeProvider,
    GameplayBenefitsQuery<SelectedSessionIdentity> reinforcementBenefits) : IEquipmentReinforcementDomainService
{
    public async ValueTask<EquipmentReinforcementResult> ReinforceAsync(
        SelectedSessionIdentity session, BusinessSlot targetSlot, int expectedItemId,
        BusinessSlot? materialSlot,
        BusinessSlot? protectionSlot,
        IEffectFootprintRecorder footprint, CancellationToken ct, EquipmentUpgradeKind kind = EquipmentUpgradeKind.Reinforcement,
        ReinforcementContribution contribution = default)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!sessions.IsInWorld(session))
            return new(EquipmentReinforcementRejection.NoSession);
        if (!EquipmentUpgradeRuleService.AcceptsReinforcementSlot(targetSlot.Space, kind, protectionSlot.HasValue)
            || expectedItemId <= 0
            || materialSlot is { } candidateMaterial
                && (!(candidateMaterial.Space.IsCarriedItemSpace() || candidateMaterial.Space == BusinessInventorySpace.SharedMaterial) || candidateMaterial == targetSlot)
            || protectionSlot is { } protection && (!protection.Space.IsCarriedItemSpace()
                || protection == targetSlot || protection == materialSlot))
            return new(EquipmentReinforcementRejection.InvalidRequest);

        var instance = await equipments.Of(session.CharacterId).FindAtAsync(targetSlot, ct).ConfigureAwait(false);
        var target = instance is null ? null : await instance.ReadAsync(ct).ConfigureAwait(false);
        if (target is null) return new(EquipmentReinforcementRejection.ItemUnavailable);
        if (!EquipmentUpgradeRuleService.AcceptsTarget(targetSlot.Space, target.Snapshot, timeProvider.GetUtcNow()))
            return new(EquipmentReinforcementRejection.InvalidRequest);
        if (target.Snapshot.ItemId != expectedItemId) return new(EquipmentReinforcementRejection.WrongItem);
        if (target.Snapshot.EquipmentLockId != 0 || target.Snapshot.SortLockFlag != 0)
            return new(EquipmentReinforcementRejection.Locked);
        if (await phantomAnvil.OwnsWeaponAsync(session.AccountId, target.ItemUid, ct).ConfigureAwait(false))
            return kind == EquipmentUpgradeKind.Reinforcement && protectionSlot is null && materialSlot is { } hammer
                ? await ReinforcePhantomAsync(session, targetSlot, hammer, target.Snapshot.ReinforcementLevel, ct).ConfigureAwait(false)
                : new(EquipmentReinforcementRejection.CannotReinforce);
        var sourceBound = materialSlot is { } requestedSource ? slots.Find(session.CharacterId, requestedSource) : null;
        var source = sourceBound is null ? null : await sourceBound.Container.GetAsync(sourceBound.Slot.Index, ct).ConfigureAwait(false);
        if (source is { ItemId: GrowthEquipmentRuleService.ReinforcementCoupon }
            && !await growthEquipment.CanUseReinforcementCouponAsync(session, target.Snapshot, source.Snapshot.Lifetime,
                timeProvider.GetUtcNow(), ct).ConfigureAwait(false))
            return new(EquipmentReinforcementRejection.CannotReinforce);
        var quote = await rules.QuoteReinforcementAsync(target.Snapshot, ct, kind,
            source is { IsPile: true } ? source.ItemId : null, protectionSlot.HasValue).ConfigureAwait(false);
        if (quote.Rejection != EquipmentReinforcementRejection.None) return new(quote.Rejection);
        var rule = quote.Rule ?? throw new InvalidOperationException("Reinforcement quote lacks its rule.");
        var resolvedKind = quote.ResolvedKind ?? kind;
        var oldLevel = target.Snapshot.ReinforcementLevel;
        var payment = rules.PriceReinforcement(quote, kind, contribution);
        if ((quote.IsTicket || quote.IsPortable) && (source is null || source.Count < 1 || source.Snapshot.SortLockFlag != 0
            || source.Snapshot.EquipmentLockId != 0
            || source.Snapshot.Lifetime.IsExpired(timeProvider.GetUtcNow())
            || await itemUse.CanUseAsync(session.CharacterId, source.ItemId, ct).ConfigureAwait(false) != ItemUsability.Allowed))
            return new(EquipmentReinforcementRejection.InvalidRequest);

        MaterialCost? materialCost = null;
        if (payment.FullyFundedMaterialSlot is { } fundedSlot)
        {
            if (materialSlot is { } supplied && supplied != fundedSlot)
                return new(EquipmentReinforcementRejection.InsufficientMaterial);
        }
        else
        {
            if (materialSlot is not { } sourceSlot
                || source is not { IsPile: true } || source.ItemId != rule.MaterialItemId
                || !EquipmentUpgradeRuleService.AcceptsMaterial(target.Snapshot, source.Snapshot, timeProvider.GetUtcNow())
                || source.Count < payment.CarriedMaterials)
                return new(EquipmentReinforcementRejection.InsufficientMaterial);
            materialCost = new(sourceSlot, rule.MaterialItemId, payment.CarriedMaterials);
        }

        EquipmentReinforcementProtectionDefinition? protectionDefinition = null;
        ItemReference? protectionItem = null;
        if (protectionSlot is { } ticketSlot)
        {
            var ticketBound = slots.Find(session.CharacterId, ticketSlot);
            protectionItem = ticketBound is null ? null
                : await ticketBound.Container.GetAsync(ticketBound.Slot.Index, ct).ConfigureAwait(false);
            if (protectionItem is not { IsPile: true, Count: > 0 }
                || protectionItem.Snapshot.Lifetime.IsExpired(timeProvider.GetUtcNow()))
                return new(EquipmentReinforcementRejection.InvalidRequest);
            protectionDefinition = await rule.ProtectionAsync(protectionItem.ItemId, ct)
                .ConfigureAwait(false);
            if (protectionDefinition is null)
                return new(EquipmentReinforcementRejection.InvalidRequest);
        }

        var character = characters.Get(session.CharacterId);
        if (await character.IdentityAsync(ct).ConfigureAwait(false) is null)
            return new(EquipmentReinforcementRejection.NoSession);
        if (await character.GoldAsync(ct).ConfigureAwait(false) < payment.CarriedGold)
            return new(EquipmentReinforcementRejection.InsufficientGold);

        if (rule.CanUseAutomaticProtection && protectionSlot is null)
        {
            var automatic = await FindAutomaticProtectionAsync(session, rule, ct).ConfigureAwait(false);
            if (automatic is { } selected)
            {
                protectionSlot = selected.Slot;
                protectionItem = selected.Item;
                protectionDefinition = selected.Definition;
            }
        }
        ImmutableArray<EquipmentReinforcementChanceBenefit> chanceBenefits = [];
        if (rule.CanUseChanceBenefits)
        {
            var snapshot = await reinforcementBenefits.ReadAsync(session, ct, GameplayBenefitScope.Global,
                GameplayBenefitScope.For(session.AccountId), GameplayBenefitScope.For(session.CharacterId)).ConfigureAwait(false);
            chanceBenefits = snapshot.Effects<EquipmentReinforcementChanceBenefit>().ToImmutableArray();
        }
        var draw = rolls.Next(rule.RollUpperBound);
        rule = rule.ResolveRoll(draw);
        var succeeded = rule.TryReinforce(draw, chanceBenefits);
        var plan = await plans.ReinforcementAsync(target, rule,
            materialCost,
            protectionSlot is { } ticket ? new(ticket, protectionItem!.ItemId, 1) : null,
            new(protectionDefinition, succeeded || quote.IsTicket ? 0 : rolls.Next(10_000), succeeded || quote.IsTicket ? 0 : rolls.Next(10_000), resolvedKind), succeeded, ct, payment.CarriedGold).ConfigureAwait(false);
        var decision = plan.Decision;
        if (decision.Rejection != EquipmentReinforcementRejection.None) return new(decision.Rejection);
        var context = new EffectExecutionContext(session.AccountId, session.CharacterId, timeProvider.GetUtcNow(), footprint, session);
        var preview = await preflight.PreviewAsync(context, plan.Effects, ct).ConfigureAwait(false);
        if (preview.Rejection != InventoryEffectRejection.None)
            return new(preview.Rejection switch
            {
                InventoryEffectRejection.NoRoom => EquipmentReinforcementRejection.NoRoom,
                InventoryEffectRejection.UnsupportedItem => EquipmentReinforcementRejection.UnsupportedOutcome,
                _ => EquipmentReinforcementRejection.InsufficientMaterial,
            });
        if (preview.RewardEntries > byte.MaxValue)
            return new(EquipmentReinforcementRejection.NoRoom);
        var applied = await effects.ApplyAsync(context, plan.Effects, ct).ConfigureAwait(false);
        var final = await EquipmentEffectReceiptProjection.FinalSlotsAsync(session.CharacterId, applied, slots, ct).ConfigureAwait(false);
        var changes = final.Select(change => new EquipmentReinforcementSlotChange(change.Slot, change.Core)).ToArray();
        var rewards = applied.Applied.SelectMany(value => value switch
        {
            { Change: StackableGrantEffectChange physical } => physical.Additions.Select(reward =>
                new EquipmentReinforcementReward(reward.Slot, reward.ItemId, reward.Count)),
            _ => Enumerable.Empty<EquipmentReinforcementReward>(),
        }).ToArray();
        var materialRemaining = materialCost is { } spent
            ? final.First(change => change.Slot == spent.Slot).Core is { } remaining && remaining.ItemId == spent.ItemId
                ? remaining.Count : 0
            : source?.Count ?? 0;
        var receipt = new EquipmentReinforcementReceipt(session, targetSlot, materialSlot,
            decision.ConsumeProtection ? protectionSlot : null, oldLevel, decision.NewLevel,
            decision.Outcome, materialRemaining, applied.Changes<GoldEffectChange>().LastOrDefault()?.Remaining
                ?? await character.GoldAsync(ct).ConfigureAwait(false),
            changes, Array.AsReadOnly(rewards), context.At);
        if (await AnnouncedLevelAsync(resolvedKind, quote.IsTicket, oldLevel, decision, ct).ConfigureAwait(false) is { } announced)
            await events.EnqueueAsync(new EquipmentUpgradeAnnounced(session.CharacterId, target.Snapshot.ItemId, resolvedKind,
                announced, decision.Outcome == EquipmentReinforcementOutcome.Succeeded), ct).ConfigureAwait(false);
        return new(EquipmentReinforcementRejection.None, receipt, payment.ContributionUsed);
    }

    private async ValueTask<EquipmentReinforcementResult> ReinforcePhantomAsync(SelectedSessionIdentity session,
        BusinessSlot target, BusinessSlot material, byte oldLevel, CancellationToken ct)
    {
        var result = await phantomAnvil.ReinforceAtNpcAsync(session, target, material, oldLevel, ct).ConfigureAwait(false);
        if (result.Equipment is not { } changed || result.Debits is not { Count: 1 } debits)
            return new(result.Outcome == PhantomAnvilOutcome.InsufficientHammers
                ? EquipmentReinforcementRejection.InsufficientMaterial : EquipmentReinforcementRejection.CannotReinforce);
        var decrement = debits[0];
        var after = timeProvider.GetUtcNow();
        var bound = slots.Find(session.CharacterId, material);
        var remaining = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        return new(EquipmentReinforcementRejection.None, new(session, target, material, null, oldLevel,
            checked((byte)result.Level), result.Outcome == PhantomAnvilOutcome.Succeeded
                ? EquipmentReinforcementOutcome.Succeeded : EquipmentReinforcementOutcome.Downgraded,
            decrement.Remaining?.Value ?? 0, await characters.Get(session.CharacterId).GoldAsync(ct).ConfigureAwait(false),
            [new(target, changed), new(material, remaining?.Snapshot)], [], after)
        {
            Mode = EquipmentReinforcementMode.PhantomAnvil,
        });
    }

    /// <summary>
    /// The level an announcement names, or null when the attempt is not announced. A success names its
    /// new level, a failure the level it started from (the client words a failure as one above it), and
    /// either is announced once that level reaches the table's <c>[notice]</c>. As on the 70 server, a
    /// ticket is announced only when it succeeds.
    /// </summary>
    private async ValueTask<byte?> AnnouncedLevelAsync(EquipmentUpgradeKind kind, bool ticket, byte oldLevel,
        EquipmentReinforcementFailureResult decision, CancellationToken ct)
    {
        var succeeded = decision.Outcome == EquipmentReinforcementOutcome.Succeeded;
        if (!succeeded && ticket) return null;
        var level = succeeded ? decision.NewLevel : oldLevel;
        return await rules.NoticeLevelAsync(kind, ct).ConfigureAwait(false) is { } notice && level >= notice
            ? level : null;
    }

    private async ValueTask<(BusinessSlot Slot, ItemReference Item,
        EquipmentReinforcementProtectionDefinition Definition)?> FindAutomaticProtectionAsync(
        SelectedSessionIdentity session, IEquipmentReinforcementRule rule, CancellationToken ct)
    {
        var available = new Dictionary<BusinessSlot, ItemReference>();
        foreach (var space in new[] { BusinessInventorySpace.QuickSlot, BusinessInventorySpace.Material })
        {
            var bound = slots.Find(session.CharacterId, new(space, 0));
            if (bound is null) continue;
            foreach (var item in await bound.Container.GetAllAsync(ct).ConfigureAwait(false))
            {
                if (!item.IsPile || item.Count <= 0 || item.Snapshot.Lifetime.IsExpired(timeProvider.GetUtcNow())) continue;
                available.Add(new(space, item.SlotIndex), item);
            }
        }
        var choice = await rule.SelectAutomaticProtectionAsync(
            available.Select(pair => new EquipmentProtectionCandidate(pair.Key, pair.Value.ItemId)).ToArray(), ct)
            .ConfigureAwait(false);
        return choice is null ? null : (choice.Slot, available[choice.Slot], choice.Definition);
    }

}
