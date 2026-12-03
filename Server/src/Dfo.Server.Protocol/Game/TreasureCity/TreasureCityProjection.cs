using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.TreasureCity;

internal sealed record TreasureCityInventoryRefresh(IReadOnlyList<BusinessSlot> Slots, DateTimeOffset At)
    : INotification<TreasureCityInventoryRefresh>;

internal sealed class TreasureCityInventorySubscriber(IEventService events) : IDomainEventSubscriber<TreasureCityInventoryChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<TreasureCityInventoryChanged> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new TreasureCityInventoryRefresh(message.Payload.Slots, message.OccurredAt), ct).ConfigureAwait(false);
}

internal sealed class TreasureCityInventoryHandler(ISelectedSessionDomainService sessions,
    ICharacterInventoryEntryDomainService inventories, IAccountInventoryEntryDomainService accounts)
    : INotificationHandler<TreasureCityInventoryRefresh>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        TreasureCityInventoryRefresh notification, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(recipient.ConnectionId, out var session) || session.CharacterId != recipient.CharacterId
            || recipient.ExpectedSession is { } expected && expected != session)
            return [];
        var inventory = await inventories.ReadCurrentAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        var account = await accounts.LoadAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        return !sessions.IsInWorld(session) ? [] : notification.Slots.Select(x => A21InventoryLayout.ToGameSlot(x).Space).Distinct()
            .Select(space => (IServerNetworkMessage)new InventoryFullSnapshotMessage(
                inventory.Containers.Single(x => x.ContainerType == space), inventory, account, notification.At)).ToArray();
    }
}

internal static class TreasureCityRegistration
{
    internal static void AddTreasureCitySlice(this IServiceCollection services)
    {
        services.AddDomainSubscriber<TreasureCityInventoryChanged, TreasureCityInventorySubscriber>(
            "treasure-city.inventory-notification", DomainEventDeliveryPolicy.LiveOnly);
        services.AddNotificationHandler<TreasureCityInventoryRefresh, TreasureCityInventoryHandler>();
    }
}
