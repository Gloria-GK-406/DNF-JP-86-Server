using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.OnlineTicketRefill;

namespace Dfo.Server.Protocol.Game.TauKingdom;

internal sealed class TauTicketNotificationSubscriber(IEventService events) : IDomainEventSubscriber<TauKingdomTicketRefilled>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<TauKingdomTicketRefilled> message, CancellationToken ct) =>
        _ = await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.CharacterId]),
            new TicketRefillInventoryRefresh(message.Payload.Slots, message.OccurredAt), ct).ConfigureAwait(false);
}
