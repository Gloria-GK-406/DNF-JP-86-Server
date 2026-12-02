using System.Collections.Immutable;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarConversionDomainService(ISelectedSessionDomainService sessions,
    ITownAreaDomainService towns, ICharacterActivityAdmission activityAdmission,
    ICharacterDomainService characters, IBusinessInventorySlotDomainService slots,
    AvatarConversionRuleService rules, IItemLifecycleDomainService lifecycle,
    IDomainTransactionAccessor transactions, TimeProvider clock) : IAvatarConversionDomainService
{
    public async ValueTask<AvatarConversionResult> ConvertAsync(SelectedSessionIdentity session, AvatarConversionInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        _ = transactions.Current ?? throw new InvalidOperationException("Avatar conversion requires a transaction.");
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId)?.Session != session
            || activityAdmission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(AvatarConversionRejection.NoSession);
        if (input.Materials.IsDefaultOrEmpty || input.Materials.Length != AvatarConversionInput.MaterialCount(input.Mode)
            || input.Materials.Any(material => material.Slot.Space != BusinessInventorySpace.Avatar)
            || input.Materials.Select(material => material.Slot).Distinct().Count() != input.Materials.Length)
            return new(AvatarConversionRejection.InvalidRequest);
        if (input.Ability > byte.MaxValue) return new(AvatarConversionRejection.InvalidAbility);

        var identity = await characters.Get(session.CharacterId).IdentityAsync(ct).ConfigureAwait(false);
        if (identity is null) return new(AvatarConversionRejection.NoSession);
        var destination = input.Materials[0].Slot;
        if (slots.Find(session.CharacterId, destination) is not { } bound)
            return new(AvatarConversionRejection.InvalidMaterial);
        var avatar = bound.Container;
        var ingredients = new List<ItemReference>(input.Materials.Length);
        foreach (var material in input.Materials)
        {
            var item = await avatar.GetAsync(material.Slot.Index, ct).ConfigureAwait(false);
            if (item is null || item.ItemId != material.TemplateId || item.Count != 1 || item.IsPile
                || item.Snapshot.IsMirror || !item.Type.HasFlag(ItemTraits.Avatar)
                || !item.Snapshot.Lifetime.IsPermanent || item.Snapshot.AvatarDetail is not { DeleteDate: 0 })
                return new(AvatarConversionRejection.InvalidMaterial);
            if (item.Snapshot is { SortLockFlag: not 0 } or { EquipmentLockId: not 0 } or { TradeRestriction: not 0 })
                return new(AvatarConversionRejection.Locked);

            ingredients.Add(item);
        }

        var seed = input.Mode == 0 ? Random.Shared.Next() : 0;
        var plan = await rules.PlanAsync(identity.Job, input, seed, ct).ConfigureAwait(false);
        if (plan.Rejection != AvatarConversionRejection.None) return new(plan.Rejection);

        // Reuse the first consumed slot even when the avatar inventory is full.
        if (destination.Index >= await avatar.OpenSlotCountAsync(ct).ConfigureAwait(false))
            return new(AvatarConversionRejection.NoRoom);
        var output = new ItemSnapshot
        {
            ItemId = plan.OutputTemplateId, Count = 1, LegacyKind = 8, Type = ItemTraits.Avatar, IsPile = false,
            Attribute = (byte)input.Ability, AvatarDetail = ArrivingAvatar.Facts(), InstanceValue = ArrivingAvatar.NewIdentity(),
        };
        foreach (var item in ingredients)
        {
            footprint.DemandActive(session);
            await ItemContainerOperations.ConsumeAsync(avatar, item, 1, lifecycle, ct).ConfigureAwait(false);
        }
        footprint.DemandActive(session);
        var created = await lifecycle.CreateAsync(output, ct).ConfigureAwait(false);
        var placed = await avatar.PutAsync(destination.Index, created, ct).ConfigureAwait(false);
        var consumed = input.Materials.Select(material => material.Slot).ToImmutableArray();
        footprint.RecordInventorySlots(session, consumed);
        return new(AvatarConversionRejection.None,
            new(session, consumed, destination, placed.Snapshot.DeepCopy(), clock.GetUtcNow()));
    }
}
