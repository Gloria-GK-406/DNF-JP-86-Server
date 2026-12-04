using System.Collections.Immutable;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.OnlineTicketRefill;

internal sealed record TicketRefillInventoryRefresh(ImmutableArray<BusinessSlot> Slots, DateTimeOffset At)
    : INotification<TicketRefillInventoryRefresh>;

internal sealed class KronosTicketNotificationSubscriber(IEventService events) : IDomainEventSubscriber<KronosTicketsRefilled>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<KronosTicketsRefilled> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new TicketRefillInventoryRefresh(message.Payload.Slots, message.OccurredAt), ct).ConfigureAwait(false);
}

internal sealed class TicketRefillInventoryRefreshHandler(ISelectedSessionDomainService sessions,
    ICharacterInventoryEntryDomainService inventories, IAccountInventoryEntryDomainService accounts) : INotificationHandler<TicketRefillInventoryRefresh>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        TicketRefillInventoryRefresh notification, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(recipient.ConnectionId, out var session) || session.CharacterId != recipient.CharacterId
            || recipient.ExpectedSession is { } expected && expected != session) return [];
        var inventory = await inventories.ReadCurrentAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        var account = await accounts.LoadAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        return sessions.IsInWorld(session)
            ? notification.Slots.Select(slot => A21InventoryLayout.ToGameSlot(slot).Space).Distinct()
                .Select(space => (IServerNetworkMessage)new InventoryFullSnapshotMessage(
                    inventory.Containers.Single(container => container.ContainerType == space), inventory, account, notification.At)).ToArray()
            : [];
    }
}
