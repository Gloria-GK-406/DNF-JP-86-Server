using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;

namespace Dfo.Server.Application.Events;

internal sealed class ManagedEventActivationNotificationSubscriber(IEventService events, ISelectedSessionSnapshotQuery online)
    : IDomainEventSubscriber<ManagedEventActivationChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<ManagedEventActivationChanged> message, CancellationToken ct) =>
        await events.ProjectAsync(new NotificationAudience.TheseSessions(online.Snapshot()),
            new EventsChanged(new EventRefreshReason.ActivationChanged(message.Payload.EventId)), ct);
}

internal sealed class ManagedEventConfigurationNotificationSubscriber(IEventService events, ISelectedSessionSnapshotQuery online)
    : IDomainEventSubscriber<ManagedEventConfigurationChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<ManagedEventConfigurationChanged> message, CancellationToken cancellationToken) =>
        await events.ProjectAsync(new NotificationAudience.TheseSessions(online.Snapshot()),
            new EventsChanged(new EventRefreshReason.ConfigurationChanged(message.Payload.EventId)), cancellationToken);
}
