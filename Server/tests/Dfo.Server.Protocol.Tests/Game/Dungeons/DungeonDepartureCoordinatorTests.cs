using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.Dungeons.Departure;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Tests.Game.Dungeons;

/// <summary>
/// AC-003: the coordinator runs participants in the one slot order, refuses an unknown slot, registers only what a
/// completed participant handed over, runs everyone before throwing, and a departure triggered again is a no-op.
/// </summary>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureCoordinatorTests
{
    [Fact]
    public async Task Participants_run_in_slot_order_whatever_their_registration_order()
    {
        var world = new DungeonDepartureWorld();
        List<string> ran = [];

        await world.Trigger(
            new Probe("audience", DungeonDepartureSlots.DeliveryAudience, ran),
            new Probe("general-1", DungeonDepartureSlots.General, ran),
            new Probe("presentation", DungeonDepartureSlots.Presentation, ran),
            new Probe("general-2", DungeonDepartureSlots.General, ran)).DepartAsync(Departure(), default);

        Assert.Equal(["presentation", "general-1", "general-2", "audience"], ran);
    }

    /// <summary>The buff reads the frozen audience before the delivery participant removes the same members from it.</summary>
    [Fact]
    public async Task The_buff_reads_the_frozen_audience_before_delivery_removes_it()
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var first = world.InWorld(1, "first");
        var second = world.InWorld(2, "second");
        world.Freeze(run.RunId, first, second);

        await world.Trigger().DepartAsync(new(run.RunId, DungeonDepartureReason.ReturnTimer, run,
            [new(first.CharacterId, first, Ended: true), new(second.CharacterId, second, Ended: true)]), default);

        Assert.Collection(world.Outbox.Sent,
            sent => world.AssertGuildBuffCleared(sent, first, 7),
            sent => world.AssertGuildBuffCleared(sent, second, 7));
        Assert.Empty(world.Registry.Find(run.RunId));
    }

    [Fact]
    public void A_participant_naming_a_slot_outside_the_table_is_refused_when_the_coordinator_is_built()
    {
        var world = new DungeonDepartureWorld();
        List<string> ran = [];

        var stray = Assert.Throws<InvalidOperationException>(() => new DungeonDepartureCoordinator(
            [new Probe("known", DungeonDepartureSlots.General, ran), new Probe("stray", new DungeonDepartureSlot("General"), ran)],
            world.Outbox, world.Logger));
        Assert.Contains(nameof(Probe), stray.Message);
        Assert.Throws<InvalidOperationException>(() => new DungeonDepartureCoordinator(
            [new Probe("none", null!, ran)], world.Outbox, world.Logger));
    }

    [Fact]
    public async Task Without_a_snapshot_the_buff_does_nothing_and_delivery_still_removes()
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var session = world.InWorld(1, "leaving");
        world.Freeze(run.RunId, session);
        world.Cards.Schedule(session.CharacterId, run.RunId);

        var trigger = world.Trigger();
        trigger.BeforeWrite(new(run.RunId, DungeonDepartureReason.GiveUp, null,
            [new(session.CharacterId, session, Ended: false)]));
        await trigger.DepartAsync(new(run.RunId, DungeonDepartureReason.GiveUp, null,
            [new(session.CharacterId, session, Ended: true)]), default);

        Assert.Empty(world.Outbox.Sent);
        Assert.Empty(world.Registry.Find(run.RunId));
        Assert.Equal([(session.CharacterId, run.RunId)], world.Cards.Cancelled);
    }

    /// <summary>
    /// One failure: the others still run, the failed participant's frames are dropped, the failure is logged and
    /// thrown as it is, and what the others changed stays changed.
    /// </summary>
    [Fact]
    public async Task A_failing_participant_loses_its_frames_and_is_thrown_after_the_others_ran()
    {
        var world = new DungeonDepartureWorld();
        var run = world.Run();
        var session = world.InWorld(1, "leaving");
        world.Freeze(run.RunId, session);
        List<string> ran = [];
        var failure = new InvalidOperationException("presentation failed");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => world.Trigger(
            new Probe("failing", DungeonDepartureSlots.Presentation, ran, session, failure),
            new Probe("sending", DungeonDepartureSlots.General, ran, session),
            new Dfo.Server.Protocol.Game.Dungeons.DungeonDeliveryDepartureParticipant(world.Registry))
            .DepartAsync(Departure(run.RunId, session), default).AsTask());

        Assert.Same(failure, thrown);
        Assert.Equal(["failing", "sending"], ran);
        var sent = Assert.Single(world.Outbox.Sent);
        Assert.Equal(Frames("sending"), sent.Delivery.RequiredDirectMessages);
        Assert.Empty(world.Registry.Find(run.RunId));
        var logged = Assert.Single(world.Logger.Entries);
        Assert.Equal(LogLevel.Warning, logged.Level);
        Assert.Same(failure, logged.Error);
        Assert.Contains(nameof(Probe), logged.Message);
        Assert.Contains(nameof(DungeonDepartureReason.GiveUp), logged.Message);
        Assert.Contains(run.RunId.ToString(), logged.Message);
    }

    [Fact]
    public async Task Several_failures_are_thrown_together_after_every_participant_ran()
    {
        var world = new DungeonDepartureWorld();
        var session = world.InWorld(1, "leaving");
        List<string> ran = [];
        var first = new InvalidOperationException("first");
        var second = new InvalidOperationException("second");

        var thrown = await Assert.ThrowsAsync<AggregateException>(() => world.Trigger(
            new Probe("first", DungeonDepartureSlots.Presentation, ran, session, first),
            new Probe("sending", DungeonDepartureSlots.General, ran, session),
            new Probe("second", DungeonDepartureSlots.DeliveryAudience, ran, session, second))
            .DepartAsync(Departure(session: session), default).AsTask());

        Assert.Equal([first, second], thrown.InnerExceptions);
        Assert.Equal(["first", "sending", "second"], ran);
        Assert.Equal(Frames("sending"), Assert.Single(world.Outbox.Sent).Delivery.RequiredDirectMessages);
        Assert.Equal([LogLevel.Warning, LogLevel.Warning], world.Logger.Entries.Select(entry => entry.Level));
    }

    /// <summary>A registration the outbox refuses fails that participant only.</summary>
    [Fact]
    public async Task A_refused_registration_counts_as_that_participants_failure()
    {
        var world = new DungeonDepartureWorld();
        var session = world.InWorld(1, "leaving");
        List<string> ran = [];
        var refusal = new InvalidOperationException("refused");
        world.Outbox.Refusal = refusal;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => world.Trigger(
            new Probe("sending", DungeonDepartureSlots.Presentation, ran, session),
            new Probe("silent", DungeonDepartureSlots.General, ran))
            .DepartAsync(Departure(session: session), default).AsTask());

        Assert.Same(refusal, thrown);
        Assert.Equal(["sending", "silent"], ran);
    }

    [Fact]
    public async Task Frames_handed_over_after_the_participant_completed_are_refused()
    {
        var world = new DungeonDepartureWorld();
        var session = world.InWorld(1, "leaving");
        var late = new LateSender();

        await world.Trigger(late).DepartAsync(Departure(session: session), default);

        Assert.Throws<InvalidOperationException>(() => late.Context!.Send(session, Frames("late")));
        Assert.Empty(world.Outbox.Sent);
    }

    /// <summary>The same departure triggered again finds nothing left to do: no frame, no removal, no cancellation.</summary>
    /// <remarks>
    /// The timer runs all three participants and takes its buff members from the frozen audience, which the first
    /// trigger emptied. A reason that clears the path's own session (party return, give-up, party leave) has no
    /// such record, so a repeat would hand that in-world session the clear frames again; no path repeats one.
    /// </remarks>
    [Fact]
    public async Task A_departure_triggered_again_changes_nothing_more()
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var leaving = world.InWorld(1, "leaving");
        var staying = world.InWorld(2, "staying");
        world.Freeze(run.RunId, leaving, staying);
        world.Cards.Schedule(leaving.CharacterId, run.RunId);
        var trigger = world.Trigger();
        DungeonDeparture departure = new(run.RunId, DungeonDepartureReason.ReturnTimer, run,
            [new(leaving.CharacterId, leaving, Ended: true)]);

        await trigger.DepartAsync(departure, default);
        var sent = world.Outbox.Sent.Count;
        var cancelled = world.Cards.Cancelled.Count;
        await trigger.DepartAsync(departure, default);

        Assert.Equal(1, sent);
        Assert.Equal(sent, world.Outbox.Sent.Count);
        Assert.Equal(cancelled, world.Cards.Cancelled.Count);
        Assert.Equal([staying], world.Registry.Find(run.RunId));
        Assert.Empty(world.Logger.Entries);
    }

    private static DungeonDeparture Departure(DungeonRunId? run = null, SelectedSessionIdentity? session = null) =>
        new(run ?? new(Guid.NewGuid()), DungeonDepartureReason.GiveUp, null,
            session is null ? [] : [new(session.CharacterId, session, Ended: true)]);

    private static IReadOnlyList<IGameServerMessage> Frames(string name) => [new CharacterBuffRemoved(name.GetHashCode())];

    /// <summary>Records that it ran, hands over frames for each member's session, then optionally fails.</summary>
    private sealed class Probe(
        string name, DungeonDepartureSlot slot, List<string> ran,
        SelectedSessionIdentity? session = null, Exception? failure = null) : IDungeonDepartureParticipant
    {
        public DungeonDepartureSlot Slot => slot;

        public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
        {
            ran.Add(name);
            if (session is not null) context.Send(session, Frames(name));
            return failure is null ? ValueTask.CompletedTask : ValueTask.FromException(failure);
        }
    }

    private sealed class LateSender : IDungeonDepartureParticipant
    {
        public IDungeonDepartureContext? Context { get; private set; }

        public DungeonDepartureSlot Slot => DungeonDepartureSlots.General;

        public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
        {
            Context = context;
            return ValueTask.CompletedTask;
        }
    }
}
