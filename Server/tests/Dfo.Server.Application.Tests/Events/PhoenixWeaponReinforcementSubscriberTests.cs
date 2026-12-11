using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

/// <summary>The phoenix weapon learns of a committed reinforcement from the shared fact, after it commits.</summary>
[Trait("Category", "Unit")]
public sealed class PhoenixWeaponReinforcementSubscriberTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_a_newly_claimable_reward_refreshes_the_owner(bool recorded)
    {
        var received = new List<EquipmentReinforced>();
        var phoenix = TestRequired.Absent<IPhoenixWeaponDomainService>((_, args) =>
        {
            if (args is not [EquipmentReinforced reinforced, CancellationToken]) return null;
            received.Add(reinforced);
            return ValueTask.FromResult(recorded);
        });
        var events = new Recorder();
        var fact = new EquipmentReinforced(new AccountId(7), new CharacterId(70), new ItemIdentity(900), 101000027, 10, 11, At);

        await new PhoenixWeaponReinforcementSubscriber(phoenix, events)
            .HandleAsync(new(Guid.NewGuid(), Guid.NewGuid(), At, Guid.NewGuid(), fact), default);

        Assert.Equal([fact], received);
        if (recorded)
            Assert.Equal([new ManagedEventProgressChanged(fact.Character, PhoenixWeaponEvent.Definition.EventId,
                PhoenixWeaponEvent.UpgradeRewardKind)], events.Enqueued);
        else
            Assert.Empty(events.Enqueued);
    }

    private sealed class Recorder : IEventService
    {
        public List<IDomainEvent> Enqueued { get; } = [];

        public ValueTask<Guid> EnqueueAsync<TEvent>(TEvent payload, CancellationToken cancellationToken = default)
            where TEvent : class, IDomainEvent
        {
            Enqueued.Add(payload);
            return ValueTask.FromResult(Guid.NewGuid());
        }

        public ValueTask DirectAsync<TEvent>(TEvent payload, CancellationToken cancellationToken = default)
            where TEvent : class, IDomainEvent => throw new NotSupportedException();

        public ValueTask<NotificationDelivery> ProjectAsync<TNotification>(NotificationAudience audience,
            TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : class, INotification<TNotification> => throw new NotSupportedException();
    }
}
