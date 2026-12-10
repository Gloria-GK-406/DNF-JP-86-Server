using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class AttendanceClearSubscriberTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");

    [Fact]
    public async Task Weekly_attendance_counts_a_redelivered_clear_once_and_signals_its_own_event()
    {
        var attendance = new Weekly();
        var events = new Recorder();
        var subscriber = new WeeklyAttendanceClearSubscriber(attendance, events);
        var clear = Clear() with { Awarded = true };

        await subscriber.HandleAsync(Envelope(clear), default);
        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Equal([(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, At)], attendance.Calls.Distinct());
        Assert.Equal([new ManagedEventProgressChanged(clear.Character, WeeklyAttendanceEvent.Definition.EventId,
            ManagedEventProgressChanged.DungeonClearKind)], events.Enqueued);
    }

    [Fact]
    public async Task Weekly_attendance_ignores_a_clear_that_paid_nothing()
    {
        var attendance = new Weekly();
        var events = new Recorder();

        await new WeeklyAttendanceClearSubscriber(attendance, events).HandleAsync(Envelope(Clear() with { Awarded = false }), default);

        Assert.Empty(attendance.Calls);
        Assert.Empty(events.Enqueued);
    }

    [Fact]
    public async Task Daily_attendance_counts_a_redelivered_participated_ordinary_clear_once()
    {
        var attendance = new Daily();
        var events = new Recorder();
        var subscriber = new DailyAttendanceClearSubscriber(attendance, events);
        var clear = Clear() with { Awarded = true, ClearOpen = true, Participated = true };

        await subscriber.HandleAsync(Envelope(clear), default);
        await subscriber.HandleAsync(Envelope(clear), default);

        Assert.Equal([(clear.Account, clear.Character, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, At)],
            attendance.Calls.Distinct());
        Assert.Equal([new ManagedEventProgressChanged(clear.Character, DailyAttendanceEvent.Definition.EventId,
            ManagedEventProgressChanged.DungeonClearKind)], events.Enqueued);
    }

    public static TheoryData<string> DailyRejections => new() { "unpaid", "practice", "absent", "closed", "special" };

    [Theory]
    [MemberData(nameof(DailyRejections))]
    public async Task Daily_attendance_ignores_clears_outside_a_paid_ordinary_participation(string rejection)
    {
        var accepted = Clear() with { Awarded = true, ClearOpen = true, Participated = true };
        var clear = rejection switch
        {
            "unpaid" => accepted with { Awarded = false },
            "practice" => accepted with { IsPractice = true },
            "absent" => accepted with { Participated = false },
            "closed" => accepted with { ClearOpen = false },
            _ => accepted with { Kind = DungeonRunKind.SeaChase },
        };
        var attendance = new Daily();
        var events = new Recorder();

        await new DailyAttendanceClearSubscriber(attendance, events).HandleAsync(Envelope(clear), default);

        Assert.Empty(attendance.Calls);
        Assert.Empty(events.Enqueued);
    }

    private static DungeonClearSettled Clear() => new(new AccountId(7), new CharacterId(70), new DungeonRunId(Guid.NewGuid()),
        88, DungeonDifficulty.Normal, DungeonRunKind.Ordinary, 60, At);

    private static DomainEventEnvelope<DungeonClearSettled> Envelope(DungeonClearSettled clear) =>
        new(Guid.NewGuid(), Guid.NewGuid(), At, Guid.NewGuid(), clear);

    /// <summary>Records each run once, the way the stores consume a run.</summary>
    private sealed class Weekly : IWeeklyAttendanceDomainService
    {
        private readonly HashSet<Guid> spent = [];
        public List<(AccountId, Guid, int, int, DateTimeOffset)> Calls { get; } = [];

        public ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset now,
            CancellationToken ct)
        {
            Calls.Add((account, runId, dungeonId, level, now));
            return ValueTask.FromResult(spent.Add(runId));
        }

        public ValueTask<WeeklyAttendanceSettings> SettingsAsync(CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<WeeklyAttendanceState> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask<AttendanceClaimResult> ClaimAsync(AccountId account, CharacterId recipient, DateTimeOffset now,
            CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Daily : IDailyAttendanceDomainService
    {
        private readonly HashSet<Guid> spent = [];
        public List<(AccountId, CharacterId, Guid, int, int, DateTimeOffset)> Calls { get; } = [];

        public ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, Guid run, int dungeon, int level,
            DateTimeOffset now, CancellationToken ct)
        {
            Calls.Add((account, character, run, dungeon, level, now));
            return ValueTask.FromResult(spent.Add(run));
        }

        public ValueTask<DailyAttendanceState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask<bool> ClaimAsync(AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct) =>
            throw new NotSupportedException();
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
