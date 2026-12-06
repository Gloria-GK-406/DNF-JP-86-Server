using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Inventory;

public enum ItemDeliveryMode { InventoryThenMail, MailOnly, InventoryOnly }
public sealed record ItemDeliveryOptions(DateTimeOffset? ExpiresAt = null, string MailDeliveryKey = "")
{
    /// <summary>Overrides the expiry of the message itself. Attachment lifetimes still use ExpiresAt and the item template.</summary>
    public DateTimeOffset? MailExpiresAt { get; init; }
    public string? MailBody { get; init; }
    public int MailGold { get; init; }
    public bool AllowEmptyMail { get; init; }
    public string? Message { get; init; }
    public bool NotifyOnline { get; init; }
    public bool RequireFullInventory { get; init; }

    public static ItemDeliveryOptions FullInventory { get; } = new() { RequireFullInventory = true };
}
/// <summary>An optional restriction within the catalog's physical stackable band.</summary>
public sealed record ItemDeliveryPlacementConstraint(BusinessSlotRange Destination, int StackLimit);
public sealed record ItemDeliveryGrant(int ItemId, int Count, ItemSnapshot? Snapshot = null, ItemRecord? Instance = null)
{
    public ushort? Durability { get; init; }
    public ItemDeliveryPlacementConstraint? PlacementConstraint { get; init; }
}
public sealed record ItemDeliveryAddition(IBusinessItemContainer Container, BusinessSlot Slot, int Count, ItemSnapshot Snapshot);
public sealed record ItemDeliveryAllocation(int ItemId, int InInventory, int Mailed, int Discarded);
public sealed record ItemDeliveryReceipt(IReadOnlyList<ItemDeliveryAddition> Inventory, IReadOnlyList<long> MailIds, long MailedCount)
{
    public IReadOnlyList<ItemSnapshot> MailedItems { get; init; } = [];
    public IReadOnlyList<ItemDeliveryAllocation> Allocations { get; init; } = [];
    public string? Message { get; init; }
}
public interface IItemDeliveryDomainService
{
    /// <summary>Unclaimed, live stackable attachments, included in quest/refill holding limits.</summary>
    ValueTask<long> PendingQuantityAsync(CharacterId character, int itemId, CancellationToken ct);
    ValueTask<ItemDeliveryReceipt> GrantToInventoryAsync(AccountId account, CharacterId character,
        IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct,
        bool mailOverflow, ItemDeliveryOptions? options = null);
    ValueTask<ItemDeliveryReceipt> GrantByMailAsync(AccountId account, CharacterId character,
        IReadOnlyList<ItemDeliveryGrant> grants, string subject, CancellationToken ct, ItemDeliveryOptions? options = null);
}
