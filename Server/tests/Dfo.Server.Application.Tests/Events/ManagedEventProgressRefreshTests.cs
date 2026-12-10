using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class ManagedEventProgressRefreshTests
{
    [Fact]
    public async Task Committed_progress_refreshes_only_that_character_with_the_events_own_signal()
    {
        var events = new Recorder();
        var fact = new ManagedEventProgressChanged(new CharacterId(10), 2208, "clear");

        await new ManagedEventProgressNotificationSubscriber(events).HandleAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch, Guid.NewGuid(), fact), default);

        var (audience, notification) = Assert.Single(events.Projected);
        Assert.Equal([new CharacterId(10)], Assert.IsType<NotificationAudience.TheseCharacters>(audience).CharacterIds);
        Assert.Equal(new EventsChanged(new EventRefreshReason.EventSignal(2208, "clear")), notification);
    }

    private sealed class Recorder : ProjectionEventService
    {
        public List<(NotificationAudience, object)> Projected { get; } = [];

        public override ValueTask<NotificationDelivery> ProjectAsync<TNotification>(NotificationAudience audience,
            TNotification notification, CancellationToken cancellationToken = default)
        {
            Projected.Add((audience, notification));
            return ValueTask.FromResult(new NotificationDelivery([]));
        }
    }
}
