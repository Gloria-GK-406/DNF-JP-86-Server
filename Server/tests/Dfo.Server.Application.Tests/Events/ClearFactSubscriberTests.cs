using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

/// <summary>The activities whose own services read the settled clear fact and apply their own rules to it.</summary>
[Trait("Category", "Unit")]
public sealed class ClearFactSubscriberTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");

    private static readonly string[] PaidOnly =
        ["bingo", "seria-commission", "phoenix-weapon", "recommended-clear", "growth-equipment", "daily-boss-tower"];

    public static TheoryData<string> Activities => new(PaidOnly.Append("beanstalk"));

    public static TheoryData<string> PaidOnlyActivities => new(PaidOnly);

    [Theory]
    [MemberData(nameof(Activities))]
    public async Task The_activity_receives_the_settled_fact_itself(string activity)
    {
        var (subscriber, received, _, _) = Create(activity, recorded: false);
        var clear = Clear(awarded: true);

        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Equal([clear], received);
    }

    [Theory]
    [MemberData(nameof(PaidOnlyActivities))]
    public async Task A_clear_that_paid_nothing_is_not_offered(string activity)
    {
        var (subscriber, received, events, _) = Create(activity, recorded: true);

        await subscriber.HandleAsync(Envelope(Clear(awarded: false)), default);

        Assert.Empty(received);
        Assert.Empty(events.Enqueued);
    }

    [Fact]
    public async Task Beanstalk_leaves_do_not_depend_on_the_clear_paying_experience()
    {
        var (subscriber, received, _, _) = Create("beanstalk", recorded: false);
        var clear = Clear(awarded: false);

        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Equal([clear], received);
    }

    [Theory]
    [MemberData(nameof(Activities))]
    public async Task Only_a_scored_growth_weapon_refreshes_the_clearing_character(string activity)
    {
        var (subscriber, _, events, eventId) = Create(activity, recorded: true);
        var clear = Clear(awarded: true);

        await subscriber.HandleAsync(Envelope(clear), default);

        if (activity == "growth-equipment")
            Assert.Equal([new ManagedEventProgressChanged(clear.Character, eventId, ManagedEventProgressChanged.DungeonClearKind)],
                events.Enqueued);
        else
            Assert.Empty(events.Enqueued);
    }

    private static (IDomainEventSubscriber<DungeonClearSettled>, List<DungeonClearSettled>, Recorder, int) Create(
        string activity, bool recorded)
    {
        var received = new List<DungeonClearSettled>();
        var events = new Recorder();
        Func<System.Reflection.MethodInfo, object?[]?, object?> answer = (method, args) =>
        {
            if (args is not [DungeonClearSettled clear, CancellationToken]) return null;
            received.Add(clear);
            return method.ReturnType == typeof(ValueTask) ? ValueTask.CompletedTask : ValueTask.FromResult(recorded);
        };
        return activity switch
        {
            "bingo" => (new BingoClearSubscriber(TestRequired.Absent<IBingoDomainService>(answer), events),
                received, events, BingoEvent.Definition.EventId),
            "seria-commission" => (new SeriaCommissionClearSubscriber(TestRequired.Absent<ISeriaCommissionDomainService>(answer),
                events), received, events, SeriaCommissionEvent.Definition.EventId),
            "phoenix-weapon" => (new PhoenixWeaponClearSubscriber(TestRequired.Absent<IPhoenixWeaponDomainService>(answer), events),
                received, events, PhoenixWeaponEvent.Definition.EventId),
            "recommended-clear" => (new RecommendedClearSubscriber(TestRequired.Absent<IRecommendedClearDomainService>(answer),
                events), received, events, RecommendedClearEvent.Definition.EventId),
            "growth-equipment" => (new GrowthEquipmentClearSubscriber(TestRequired.Absent<IGrowthEquipmentDomainService>(answer),
                events), received, events, GrowthEquipmentEvent.Definition.EventId),
            "daily-boss-tower" => (new DailyBossTowerClearSubscriber(TestRequired.Absent<IDailyBossTowerDomainService>(answer),
                events), received, events, DailyBossTowerEvent.Definition.EventId),
            _ => (new BeanstalkClearSubscriber(TestRequired.Absent<IBeanstalkDomainService>(answer), events),
                received, events, BeanstalkEvent.Definition.EventId),
        };
    }

    private static DungeonClearSettled Clear(bool awarded) => new(new AccountId(7), new CharacterId(70),
        new DungeonRunId(Guid.NewGuid()), 88, DungeonDifficulty.Normal, DungeonRunKind.Ordinary, 60, At)
    {
        Awarded = awarded, ClearOpen = true, ClearedAt = At, ConsumesFatigue = true, Participated = true,
    };

    private static DomainEventEnvelope<DungeonClearSettled> Envelope(DungeonClearSettled clear) =>
        new(Guid.NewGuid(), Guid.NewGuid(), At, Guid.NewGuid(), clear);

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
