using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Mail;

namespace Dfo.Server.Application.Inventory;

internal sealed class ItemDeliveryDomainService(IItemPlacementRuleService placements,
    IItemArrivalRuleService arrivals, IItemLifecycleDomainService lifecycle,
    ICharacterBusinessInventoryDomainService inventories, ICharacterTable owners,
    IDomainTransactionAccessor transactions, IMailboxDomainService mailbox,
    IItemDeliveryRuleService rules, IEquipmentQualitySeedSource seeds, IEventService events) : IItemDeliveryDomainService
{
    public async ValueTask<long> PendingQuantityAsync(CharacterId character, int itemId, CancellationToken ct) =>
        (await mailbox.InboxAsync(character, ct).ConfigureAwait(false))
        .SelectMany(x => x.Attachments).Where(x => !x.Claimed)
        .Select(x => x.Asset).OfType<MailAsset.Stackable>().Where(x => x.ItemId == itemId)
        .Sum(x => (long)x.Count);

    public ValueTask<ItemDeliveryReceipt> GrantToInventoryAsync(AccountId account, CharacterId character,
        IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct,
        bool mailOverflow, ItemDeliveryOptions? options = null) =>
        GrantAsync(account, character, grants, source, ct, toMailbox: false, mailOverflow, options);

    public ValueTask<ItemDeliveryReceipt> GrantByMailAsync(AccountId account, CharacterId character,
        IReadOnlyList<ItemDeliveryGrant> grants, string subject, CancellationToken ct, ItemDeliveryOptions? options = null) =>
        GrantAsync(account, character, grants, subject, ct, toMailbox: true, mailOverflow: false, options);

    private async ValueTask<ItemDeliveryReceipt> GrantAsync(AccountId account, CharacterId character,
        IReadOnlyList<ItemDeliveryGrant> grants, string subject, CancellationToken ct,
        bool toMailbox, bool mailOverflow, ItemDeliveryOptions? options)
    {
        var transaction = transactions.Current ?? throw new InvalidOperationException("Item delivery requires the use-case transaction.");
        try
        {
            if (string.IsNullOrWhiteSpace(subject) && (!toMailbox || string.IsNullOrWhiteSpace(options?.MailBody))
                || options?.RequireFullInventory == true && (toMailbox || mailOverflow)
                || options is { MailGold: < 0 } || !toMailbox && options is { MailGold: > 0 })
                throw new ArgumentException("Invalid delivery context.");
            if (await owners.FindOwnerAsync(character, ct).ConfigureAwait(false) != account)
                throw new InvalidOperationException("Item recipient is unavailable.");
            var added = new List<ItemDeliveryAddition>();
            var overflow = new List<ItemRecord>();
            var allocations = new List<ItemDeliveryAllocation>(grants.Count);
            foreach (var grant in grants)
            {
                if (grant.ItemId <= 0 || grant.Count <= 0 || grant.Instance is not null && grant.Snapshot is not null)
                    throw new ArgumentException("Invalid item grant.");
                var placement = await placements.PlacementForAsync(grant.ItemId, ct).ConfigureAwait(false)
                    ?? throw new InvalidDataException($"Unknown reward {grant.ItemId}.");
                if (placement.WorldClass is not (ItemWorldClass.Interchangeable or ItemWorldClass.Equipment or ItemWorldClass.Avatar or ItemWorldClass.Creature)
                    || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                    throw new InvalidDataException($"Reward {grant.ItemId} has no physical delivery route.");
                if (grant.PlacementConstraint is { } constraint)
                {
                    var band = constraint.Destination;
                    if (placement.WorldClass != ItemWorldClass.Interchangeable || band.Space != placement.Destination.Space
                        || band.FirstIndex < placement.Destination.FirstIndex || band.LastIndex > placement.Destination.LastIndex
                        || band.FirstIndex > band.LastIndex || constraint.StackLimit < 0)
                        throw new InvalidDataException("Reward placement may only restrict its catalog band.");
                    placement = placement with { Destination = band, StackLimit = Math.Min(
                        placement.StackLimit > 0 ? placement.StackLimit : int.MaxValue,
                        constraint.StackLimit > 0 ? constraint.StackLimit : int.MaxValue) };
                }
                var template = grant.Instance?.Snapshot ?? grant.Snapshot
                    ?? await rules.TemplateAsync(grant.ItemId, ct).ConfigureAwait(false);
                if (grant.Instance is null) template = await lifecycle.PrepareNewAsync(template, ct).ConfigureAwait(false);
                if (options?.ExpiresAt is { } expiresAt)
                {
                    if (grant.Instance is not null || template.LegacyKind == 8)
                        throw new InvalidDataException("A delivery deadline only applies to new non-avatar grants.");
                    var deadline = checked((int)expiresAt.ToUnixTimeSeconds());
                    if (deadline <= 0) throw new InvalidDataException("Invalid delivery deadline.");
                    template = template with { ExpireTime = template.Lifetime.IsPermanent
                        ? deadline : Math.Min(template.Lifetime.Deadline, deadline) };
                }
                if (grant.Instance is not null && grant.Durability is { } changed && changed != template.Durability)
                    throw new InvalidDataException("An existing reward instance cannot be rewritten during delivery.");
                if (grant.Durability is { } durability) template = template with { Durability = durability };
                if (template.ItemId != grant.ItemId || template.LegacyKind != placement.ItemKind || template.Type != placement.Traits
                    || template.IsPile != (placement.WorldClass == ItemWorldClass.Interchangeable) || template.IsMirror)
                    throw new InvalidDataException("Reward instance does not match its template.");
                if (grant.Instance is not null && grant.Instance.Count != grant.Count)
                    throw new InvalidDataException("Reward instance quantity disagrees.");
                if (grant.Instance is not null && !template.IsPile && grant.Count != 1)
                    throw new InvalidDataException("An equipment instance cannot be duplicated.");
                var destinations = toMailbox ? [] : Destinations(character, placement, grant.PlacementConstraint is not null);
                var remaining = grant.Count;
                var stocked = 0;
                var mailed = 0;
                var discarded = 0;
                while (remaining > 0)
                {
                    var amount = template.IsPile ? remaining : 1;
                    var record = grant.Instance ?? await lifecycle.CreateAsync(template with
                    {
                        Count = amount, ItemUid = null,
                        InstanceValue = template.IsPile ? 0 : template.InstanceValue != 0 ? template.InstanceValue : seeds.Next(),
                    }, ct).ConfigureAwait(false);
                    remaining -= amount;
                    if (toMailbox)
                    {
                        overflow.Add(record);
                        mailed += amount;
                        continue;
                    }

                    ItemRecord? pending = record;
                    while (pending is not null)
                    {
                        var arrival = await ItemContainerOperations.PlanArrivalAsync(arrivals, destinations, placement,
                            pending.Snapshot, pending.Count, ct, restrictToBand: grant.PlacementConstraint is not null,
                            allowPartialShared: true).ConfigureAwait(false);
                        if (arrival is ItemArrival.NoRoom)
                        {
                            if (options?.RequireFullInventory == true) throw new ContainerAdditionException(ContainerAdditionFailure.NoRoom);
                            if (mailOverflow)
                            {
                                overflow.Add(pending);
                                mailed += pending.Count;
                            }
                            else
                            {
                                discarded += pending.Count + remaining;
                                await lifecycle.DeleteItemAsync(pending, ct).ConfigureAwait(false);
                                remaining = 0;
                            }
                            break;
                        }
                        var (slot, count) = ItemContainerOperations.ArrivalTarget(arrival);
                        var bag = destinations.Single(x => x.Space == slot.Space);
                        var (placed, remainder) = await ItemContainerOperations.ReceiveArrivalAsync(bag, arrival, pending, lifecycle, ct)
                            .ConfigureAwait(false);
                        pending = remainder;
                        await bag.FlushAsync(ct).ConfigureAwait(false);
                        added.Add(new(bag, slot, count, placed.Snapshot));
                        stocked += count;
                    }
                }
                allocations.Add(new(grant.ItemId, stocked, mailed, discarded));
            }
            var body = options?.MailBody ?? (toMailbox ? "奖励已通过邮件发放。" : "背包空间不足，剩余奖励已通过邮件发放。");
            var ids = await ItemRewardMail.SendAsync(mailbox, character, subject, body, overflow, options,
                sendEmpty: toMailbox && options?.AllowEmptyMail == true, ct)
                .ConfigureAwait(false);
            var message = added.Count > 0 || ids.Count > 0 ? options?.Message : null;
            if (options?.NotifyOnline == true && (added.Count > 0 || message is not null))
                await events.EnqueueAsync(new ItemDeliveryCommitted(character, [.. added.Select(x => x.Slot).Distinct()], message), ct)
                    .ConfigureAwait(false);
            return new(added, ids, overflow.Sum(x => (long)x.Count))
            {
                MailedItems = overflow.Select(x => x.Snapshot.DeepCopy()).ToArray(),
                Allocations = allocations,
                Message = options?.NotifyOnline == true ? null : message,
            };
        }
        catch
        {
            if (transaction is not DomainTransaction { IsSettled: true }) transaction.RequireRollback();
            throw;
        }
    }

    private IReadOnlyList<IBusinessItemContainer> Destinations(CharacterId character, ItemPlacement placement, bool restricted)
    {
        var space = placement.Destination.Space;
        var target = inventories.GetStore(character, BusinessInventoryOwnership.StoreOf(space)).GetContainer(space, isDefault: true);
        return restricted || space == BusinessInventorySpace.SharedMaterial || !ItemSlotRuleService.AllowsQuickSlot(placement)
            ? [target]
            : [target, inventories.GetStore(character, BusinessInventoryStoreKind.Item).GetContainer(BusinessInventorySpace.QuickSlot, isDefault: true)];
    }
}
