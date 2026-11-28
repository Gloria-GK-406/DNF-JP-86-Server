using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarTreatmentDomainService(ISelectedSessionDomainService sessions,
    ITownAreaDomainService towns, IDungeonParticipationDomainService participation, IBusinessInventorySlotDomainService slots,
    ICharacterBusinessInventoryDomainService inventory, AvatarTreatmentRuleService rules,
    IOpeningEffectPlanRuleService materialPlans, IMaterialConsumptionDomainService materials, TimeProvider clock)
    : IAvatarTreatmentDomainService
{
    public async ValueTask<AvatarTreatmentResult> ApplyAsync(SelectedSessionIdentity session, AvatarTreatmentInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId)?.Session != session
            || participation.Find(session.CharacterId) is not null
            || input.Source.Space is not (BusinessInventorySpace.QuickSlot or BusinessInventorySpace.Consumable or BusinessInventorySpace.Material)
            || input.Target.Space != BusinessInventorySpace.Avatar)
            return new(AvatarTreatmentRejection.InvalidRequest);

        var source = slots.Find(session.CharacterId, input.Source);
        var target = slots.Find(session.CharacterId, input.Target);
        var supply = source is null ? null : await source.Container.GetAsync(input.Source.Index, ct).ConfigureAwait(false);
        var avatar = target is null ? null : await target.Container.GetAsync(input.Target.Index, ct).ConfigureAwait(false);
        var at = clock.GetUtcNow();
        if (supply is not { IsPile: true, Count: > 0 } || Unavailable(supply.Snapshot, at)
            || avatar is not { IsPile: false, Snapshot.AvatarDetail: { } detail } || !avatar.Type.HasFlag(ItemTraits.Avatar)
            || Unavailable(avatar.Snapshot, at) || detail.DeleteDate > 0 && detail.DeleteDate <= at.ToUnixTimeSeconds()
            || input.Selection is { } selection && (supply.ItemId != selection.SourceItemId || avatar.ItemId != selection.TargetItemId))
            return new(AvatarTreatmentRejection.ItemUnavailable);

        var plan = await rules.PlanAsync(supply.ItemId, avatar.Snapshot, input.Selection, ct).ConfigureAwait(false);
        if (plan is not { } edit) return new(AvatarTreatmentRejection.NotApplicable);

        var held = new List<OpeningHeldItem> { new(input.Source, supply) };
        foreach (var id in edit.Costs.Select(cost => cost.ItemId).Distinct())
        {
            var candidates = await inventory.FindCarriedItemsAsync(session.CharacterId, id, ct).ConfigureAwait(false);
            if (candidates is null) continue;
            held.AddRange(candidates.Where(item => item.BusinessSlot is { } slot && slot.Space.IsCarriedItemSpace()
                && !Unavailable(item.Snapshot, at)).Select(item => new OpeningHeldItem(item.BusinessSlot!.Value, item)));
        }
        RecipeEffectCosts costs;
        try
        {
            costs = materialPlans.MaterialCosts(edit.Costs.Prepend(new RecipeAmount(supply.ItemId, 1)), 1, held, at);
        }
        catch (OpeningRejectedException error) when (error.Reason is OpeningRejection.MissingMaterial or OpeningRejection.InvalidRequest)
        {
            return new(AvatarTreatmentRejection.MaterialUnavailable);
        }

        footprint.DemandActive(session);
        var paid = await materials.ConsumeAsync(session,
            costs.Items.Select(cost => new MaterialCost(cost.Slot, cost.ItemId, cost.Count)).ToArray(), ct).ConfigureAwait(false);
        if (!paid.Success) return new(AvatarTreatmentRejection.MaterialUnavailable);

        var updated = await target!.Container.UpdateAsync(avatar, item => edit.Option is { } option
            ? item with { Attribute = option }
            : item with { AvatarDetail = item.AvatarDetail! with { Color1 = edit.Color!.Value } }, ct).ConfigureAwait(false);
        footprint.RecordInventorySlots(session, [input.Target, .. paid.Debits.Select(debit => debit.Cost.Slot)]);
        return new(AvatarTreatmentRejection.None, new(session, input, updated.Snapshot, paid.Debits, at));
    }

    private static bool Unavailable(ItemSnapshot item, DateTimeOffset at) =>
        item.IsMirror || item.EquipmentLockId != 0 || item.SortLockFlag != 0 || item.Lifetime.IsExpired(at);
}
