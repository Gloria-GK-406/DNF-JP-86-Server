using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarDisjointDomainService(ISelectedSessionDomainService sessions,
    IOnlineCharacterRuntimeDomainService runtime, IBusinessInventorySlotDomainService slots,
    AvatarDisjointRuleService rules, IItemPlacementRuleService placement, IItemLifecycleDomainService lifecycle,
    IItemDeliveryDomainService delivery, TimeProvider clock) : IAvatarDisjointDomainService
{
    public async ValueTask<AvatarDisjointResult> DisjointAsync(SelectedSessionIdentity session, BusinessSlot source,
        int expectedItemId, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (expectedItemId <= 0 || source.Space != BusinessInventorySpace.Avatar
            || !sessions.IsInWorld(session) || runtime.StandingOf(session) is null)
            return new(AvatarDisjointRejection.InvalidRequest);
        if (slots.Find(session.CharacterId, source) is not { } bound
            || await bound.Container.GetAsync(source.Index, ct).ConfigureAwait(false) is not { } item
            || item.ItemId != expectedItemId)
            return new(AvatarDisjointRejection.ItemUnavailable);
        if (!IsEligible(item.Snapshot)) return new(AvatarDisjointRejection.CannotDisjoint);

        var grants = await rules.RollAsync(item.ItemId, Random.Shared.Next(), ct).ConfigureAwait(false);
        if (grants.Count == 0) return new(AvatarDisjointRejection.CannotDisjoint);
        foreach (var grant in grants)
            if (await placement.PlacementForAsync(grant.ItemId, ct).ConfigureAwait(false) is not
                { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: BusinessInventorySpace.AvatarEmblem })
                return new(AvatarDisjointRejection.CannotDisjoint);

        var at = clock.GetUtcNow();
        await ItemContainerOperations.ConsumeAsync(bound.Container, item, 1, lifecycle, ct).ConfigureAwait(false);
        var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId, grants, "装扮分解",
            ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        var rewards = receipt.Inventory.Select(row => new AvatarDisjointReward(row.Slot, row.Count, row.Snapshot)).ToArray();
        footprint.RecordInventorySlots(session, [source, .. rewards.Select(row => row.Slot)]);
        return new(AvatarDisjointRejection.None, new(session, source, rewards, at));
    }

    private static bool IsEligible(ItemSnapshot item)
    {
        if (item.IsPile || item.Count != 1 || item.IsMirror || !item.Type.HasFlag(ItemTraits.Avatar)
            || item.SortLockFlag != 0 || item.EquipmentLockId != 0 || item.TradeRestriction != 0
            || !item.Lifetime.IsPermanent || item.AvatarDetail is not { DeleteDate: 0, JewelSocket: { Length: 30 } sockets }
            || item.EmblemId1 != 0 || item.EmblemId2 != 0)
            return false;
        // Each 6-byte avatar socket stores its color first and its embedded template ID after it.
        for (var i = 0; i < sockets.Length; i += 6)
            if (BinaryPrimitives.ReadInt32LittleEndian(sockets.AsSpan(i + 2)) != 0) return false;
        return true;
    }
}
