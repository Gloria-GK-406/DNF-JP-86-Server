using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Raids;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class EventInformationIdentityTests
{
    private static readonly DateTimeOffset At = new(2026, 10, 19, 0, 0, 0, TimeSpan.Zero);
    private static EventInfo Dependency(DateTimeOffset until) => new(69, "", "", "", "", "", At, until, "") { HasDetail = false };

    [Fact]
    public async Task Shared_identity_is_sent_once_even_when_owners_have_different_periods()
    {
        var service = Create([Owner(2215, Dependency(At.AddDays(1))), Owner(2330, Dependency(At.AddDays(2)))]);
        var list = await service.GetEventInfoListAsync(new(1), At, default);
        Assert.Single(list, x => x.EventId == 69);
    }

    [Fact]
    public async Task Conflicting_wire_content_is_not_silently_hidden_by_deduplication()
    {
        var service = Create([Owner(2215, Dependency(At.AddDays(1))), Owner(2330, Dependency(At.AddDays(1)) with { StartNotice = "different" })]);
        await Assert.ThrowsAsync<InvalidDataException>(async () => await service.GetEventInfoListAsync(new(1), At, default));
    }

    [Fact]
    public async Task A_scheduled_contribution_does_not_require_an_event_info_row()
    {
        var service = Create([Scheduled(1_999_999, new() { DungeonOrder = 10 }, new() { Dungeons = [9999] })]);

        var open = await service.ReadPlayerContributionsAsync(new(1), At, default);
        Assert.Empty(open.Information);
        Assert.Equal(new ScheduledDungeonState(9999, true), Assert.Single(open.Dungeons));

        var expired = await service.ReadPlayerContributionsAsync(new(1), At.AddDays(1), default);
        Assert.Empty(expired.Information);
        Assert.Equal(new ScheduledDungeonState(9999, false), Assert.Single(expired.Dungeons));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scheduled_rows_follow_the_order_declared_for_each_frame_kind(bool reverseRegistration)
    {
        var first = Scheduled(9001, new()
        {
            DungeonOrder = 20,
            Activities = new(10, [(4, 1)]),
            QuestOrder = 20,
        }, new() { Dungeons = [101, 100], Quests = [501] });
        var second = Scheduled(9002, new()
        {
            DungeonOrder = 10,
            Activities = new(20, [(4, 2)]),
            QuestOrder = 10,
        }, new() { Dungeons = [200], Quests = [502] });
        var service = Create(reverseRegistration ? [second, first] : [first, second]);
        var snapshot = await service.ReadPlayerContributionsAsync(new(1), At, default);

        Assert.Equal([200, 101, 100], snapshot.Dungeons.Select(x => x.DungeonId));
        Assert.Equal([1, 2], snapshot.Activities.Select(x => x.ContentId));
        Assert.Equal([502, 501], snapshot.Quests.Select(x => x.QuestId));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(23, true)]
    public async Task Raid_channel_catalog_controls_event_info_entry(byte environment, bool raidChannelEnabled)
    {
        var raid = new AntonRaidEventInfoDomainService(new Catalog(environment));
        var service = Create([], raid);

        var list = await service.GetEventInfoListAsync(new(1), At, default);

        Assert.Empty((await service.ListAsync(At, default)).Entries);

        if (raidChannelEnabled)
        {
            var entry = Assert.Single(list);
            Assert.Equal(181, entry.EventId);
            Assert.False(entry.HasDetail);
            Assert.Empty(entry.StartNotice);
            Assert.Empty(entry.EndNotice);
        }
        else
        {
            Assert.Empty(list);
        }
    }

    private sealed class Catalog(byte environment) : IChannelContentRuleService
    {
        public string ScriptVersion => throw new NotSupportedException();
        public ValueTask<byte[]> ReadScriptAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<ChannelServerInfo>> ChannelsAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ChannelServerInfo>>([new(200, "#ch.200", 250, 0, "127.0.0.1", 10200, environment)]);
    }

    private sealed class UnusedLifecycle : IManagedEventLifecycleDomainService
    {
        public IReadOnlyList<int> EventIds => [];
        public ValueTask<ManagedEventActivationState?> AppliedAsync(int eventId, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> ReconcileAsync(int eventId, DateTimeOffset now, CancellationToken ct, bool notifyClients = true) => throw new NotSupportedException();
    }

    private static EventManagementDomainService Create(RegisteredManagedEvent[] events, params ITrunkEventInfoDomainService[] standalone) =>
        new(new(events, TestRequired.Absent<IEventPersistence>((_, _) => ValueTask.FromResult<EventConfiguration?>(null)),
            new EventPeriodRuleService(), TestRequired.TransactionScope()), new UnusedLifecycle(), standalone);

    // The dynamic surface stands in for an owner whose marker row differs from the declared one.
    private static RegisteredManagedEvent Owner(int id, EventInfo contribution) =>
        new(typeof(Information), new(id, $"owner-{id}", new(0, "initial", true, "Owner", "Owner", "", "", "", At, contribution.EndsAt), false)
        {
            Calendar = [ManagedEventCalendarRow.Marker(contribution.EventId)],
        }, new Information(contribution));

    private static RegisteredManagedEvent Scheduled(int id, ManagedEventScheduledTargets targets,
        ManagedEventControlledContent content) =>
        new(typeof(object), new(id, $"scheduled-{id}", new(0, "initial", true, "Scheduled", "Scheduled", "", "", "", At, At.AddDays(1)),
            SupportsNewSeason: false) { ScheduledTargets = targets, ControlledContent = content }, new object());

    private sealed class Information(EventInfo contribution) : IManagedEventDynamicSurface
    {
        public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) => [contribution];
    }
}
