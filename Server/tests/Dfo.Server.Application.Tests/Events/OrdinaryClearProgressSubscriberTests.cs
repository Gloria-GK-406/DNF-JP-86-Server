using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

/// <summary>The activities that count any paid ordinary clear, each through its own record call.</summary>
[Trait("Category", "Unit")]
public sealed class OrdinaryClearProgressSubscriberTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");

    public static TheoryData<string> Activities => new() { "four-day", "pair-puzzle", "lucky-balloon", "snorkeling" };

    [Theory]
    [MemberData(nameof(Activities))]
    public async Task A_changed_record_signals_the_activity_for_the_clearing_character(string activity)
    {
        var (subscriber, calls, events, eventId) = Create(activity, recorded: true);
        var clear = Accepted();

        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Equal([(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, At)], calls);
        Assert.Equal([new ManagedEventProgressChanged(clear.Character, eventId, ManagedEventProgressChanged.DungeonClearKind)],
            events.Enqueued);
    }

    [Theory]
    [MemberData(nameof(Activities))]
    public async Task An_unchanged_record_sends_no_signal(string activity)
    {
        var (subscriber, calls, events, _) = Create(activity, recorded: false);

        await subscriber.HandleAsync(Envelope(Accepted()), default);

        Assert.Single(calls);
        Assert.Empty(events.Enqueued);
    }

    public static TheoryData<string, string> Rejections()
    {
        var data = new TheoryData<string, string>();
        foreach (var activity in new[] { "four-day", "pair-puzzle", "lucky-balloon", "snorkeling" })
            foreach (var rejection in new[] { "unpaid", "practice", "closed", "special" })
                data.Add(activity, rejection);
        return data;
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public async Task Clears_outside_a_paid_ordinary_clear_are_not_recorded(string activity, string rejection)
    {
        var (subscriber, calls, events, _) = Create(activity, recorded: true);
        var clear = rejection switch
        {
            "unpaid" => Accepted() with { Awarded = false },
            "practice" => Accepted() with { IsPractice = true },
            "closed" => Accepted() with { ClearOpen = false },
            _ => Accepted() with { Kind = DungeonRunKind.SeaChase },
        };

        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Empty(calls);
        Assert.Empty(events.Enqueued);
    }

    private static (IDomainEventSubscriber<DungeonClearSettled>, List<(AccountId, Guid, int, int, DateTimeOffset)>, Recorder, int)
        Create(string activity, bool recorded)
    {
        var calls = new List<(AccountId, Guid, int, int, DateTimeOffset)>();
        var events = new Recorder();
        Func<System.Reflection.MethodInfo, object?[]?, object?> answer = (method, args) =>
        {
            if (method.Name != "RecordClearAsync") return null;
            calls.Add(((AccountId)args![0]!, (Guid)args[1]!, (int)args[2]!, (int)args[3]!, (DateTimeOffset)args[4]!));
            return ValueTask.FromResult(recorded);
        };
        return activity switch
        {
            "four-day" => (new FourDayChallengeClearSubscriber(TestRequired.Absent<IFourDayChallengeDomainService>(answer), events),
                calls, events, FourDayChallengeEvent.Definition.EventId),
            "pair-puzzle" => (new PairPuzzleClearSubscriber(TestRequired.Absent<IPairPuzzleDomainService>(answer), events),
                calls, events, PairPuzzleEvent.Definition.EventId),
            "lucky-balloon" => (new LuckyBalloonClearSubscriber(TestRequired.Absent<ILuckyBalloonDomainService>(answer), events),
                calls, events, LuckyBalloonEvent.Definition.EventId),
            _ => (new SnorkelingClearSubscriber(TestRequired.Absent<ISnorkelingDomainService>(answer), events),
                calls, events, SnorkelingEvent.Definition.EventId),
        };
    }

    private static DungeonClearSettled Accepted() => new(new AccountId(7), new CharacterId(70), new DungeonRunId(Guid.NewGuid()),
        88, DungeonDifficulty.Normal, DungeonRunKind.Ordinary, 60, At) { Awarded = true, ClearOpen = true };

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
