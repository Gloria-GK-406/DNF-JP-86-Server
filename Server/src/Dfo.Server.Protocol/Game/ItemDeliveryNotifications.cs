using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game;

internal sealed record ItemDeliveryRefresh(IReadOnlyList<BusinessSlot> Slots, DateTimeOffset At, string? Message = null)
    : INotification<ItemDeliveryRefresh>;
internal sealed class ItemDeliverySubscriber(IEventService events) : IDomainEventSubscriber<ItemDeliveryCommitted>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<ItemDeliveryCommitted> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.Character]),
            new ItemDeliveryRefresh(message.Payload.Slots, message.OccurredAt, message.Payload.Message), ct).ConfigureAwait(false);
}
internal sealed class ItemDeliveryRefreshHandler(ISelectedSessionDomainService sessions,
    IBusinessInventorySlotDomainService inventory) : INotificationHandler<ItemDeliveryRefresh>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient, ItemDeliveryRefresh notification, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(recipient.ConnectionId, out var session) || session.CharacterId != recipient.CharacterId
            || recipient.ExpectedSession is { } expected && expected != session) return [];
        var changed = new List<(GameSlot Slot, InventoryItemState Item)>();
        foreach (var slot in notification.Slots.Distinct())
        {
            var bound = inventory.Find(session.CharacterId, slot);
            var item = bound is null ? null : await bound.Container.GetAsync(slot.Index, ct).ConfigureAwait(false);
            if (item is null) continue;
            var wire = A21InventoryLayout.ToGameSlot(slot);
            changed.Add((wire, new(item.ItemUid, wire.Index, item.Snapshot.ToCore(), item.Snapshot.AvatarDetail)));
        }
        if (!sessions.IsInWorld(session)) return [];
        return [.. ItemGrantWireProjection.SlotFrames(changed, notification.At),
            .. ItemGrantWireProjection.NoticeFrames(notification.Message)];
    }
}
