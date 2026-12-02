using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CardReward;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Dungeons.Departure;
using Dfo.Server.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Tests.Game.Dungeons;

/// <summary>
/// RQ-003: each of the three shared finishes declares the reasons and members it applies to, so the spec's finish
/// matrix holds once the paths hand their departures to the trigger.
/// </summary>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureParticipantTests
{
    public static TheoryData<DungeonDepartureReason> Reasons() => [.. Enum.GetValues<DungeonDepartureReason>()];

    [Theory]
    [MemberData(nameof(Reasons))]
    public async Task The_buff_is_cleared_for_the_six_reasons_that_clear_it_today(DungeonDepartureReason reason)
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var session = world.InWorld(1, "buff");
        world.Freeze(run.RunId, session);

        await world.Trigger().DepartAsync(new(run.RunId, reason, run, [new(session.CharacterId, session, Ended: true)]), default);

        var applies = reason is DungeonDepartureReason.PartyReturn or DungeonDepartureReason.GiveUp
            or DungeonDepartureReason.PartyLeave or DungeonDepartureReason.ReturnTimer or DungeonDepartureReason.NewRun
            or DungeonDepartureReason.ReturnToSelection;
        if (applies) world.AssertGuildBuffCleared(Assert.Single(world.Outbox.Sent), session, 7);
        else Assert.Empty(world.Outbox.Sent);
    }

    [Theory]
    [InlineData("not in world")]
    [InlineData("no snapshot")]
    [InlineData("not ended")]
    [InlineData("no session")]
    public async Task The_buff_is_not_cleared_for_a_member_it_cannot_reach(string why)
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var session = why == "not in world" ? world.Selected(1, "buff") : world.InWorld(1, "buff");
        world.Freeze(run.RunId, session);
        DungeonDepartingMember member = why switch
        {
            "not ended" => new(session.CharacterId, session, Ended: false),
            "no session" => new(session.CharacterId, null, Ended: true),
            _ => new(session.CharacterId, session, Ended: true),
        };

        await world.Trigger().DepartAsync(
            new(run.RunId, DungeonDepartureReason.GiveUp, why == "no snapshot" ? null : run, [member]), default);

        Assert.Empty(world.Outbox.Sent);
    }

    /// <summary>
    /// The timer, a new run and a return to selection take their members from the frozen audience, so a session it
    /// does not hold gets no frame; a party return, a give-up and a party leave clear the current session their path
    /// names, frozen or not.
    /// </summary>
    [Theory]
    [InlineData(DungeonDepartureReason.ReturnTimer, false)]
    [InlineData(DungeonDepartureReason.NewRun, false)]
    [InlineData(DungeonDepartureReason.ReturnToSelection, false)]
    [InlineData(DungeonDepartureReason.PartyReturn, true)]
    [InlineData(DungeonDepartureReason.GiveUp, true)]
    [InlineData(DungeonDepartureReason.PartyLeave, true)]
    public async Task Only_the_reasons_taken_from_the_frozen_audience_require_the_session_to_be_in_it(
        DungeonDepartureReason reason, bool cleared)
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var session = world.InWorld(1, "unfrozen");
        world.Freeze(run.RunId, world.InWorld(2, "frozen"));

        await world.Trigger(new DungeonBuffDepartureParticipant(world.Registry, world.Sessions)).DepartAsync(
            new(run.RunId, reason, run, [new(session.CharacterId, session, Ended: true)]), default);

        if (cleared) world.AssertGuildBuffCleared(Assert.Single(world.Outbox.Sent), session, 7);
        else Assert.Empty(world.Outbox.Sent);
    }

    /// <summary>The giant dragon card active at entry is removed; a clear that drew that same card shows it again.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData(111, false)]
    [InlineData(110, true)]
    public async Task The_giant_dragon_entry_card_is_cleared_and_shown_again_when_it_is_the_drawn_clear_card(
        int? clearCard, bool shownAgain)
    {
        var world = new DungeonDepartureWorld();
        var session = world.InWorld(1, "dragon");
        var run = world.GiantDragonRun(session.CharacterId, card: 110, active: true) with
        {
            ModeState = clearCard is { } drawn ? new DungeonRunModeState.GiantDragon(drawn) : null,
        };
        world.Freeze(run.RunId, session);

        await world.Trigger().DepartAsync(
            new(run.RunId, DungeonDepartureReason.ReturnToSelection, run, [new(session.CharacterId, session, Ended: true)]), default);

        var sent = Assert.Single(world.Outbox.Sent);
        Assert.Equal(session.ConnectionId, sent.Connection);
        IGameServerMessage[] expected = shownAgain
            ? [new CharacterBuffRemoved(110), new CharacterBuffAdded(110, State1: 0)]
            : [new CharacterBuffRemoved(110)];
        Assert.Equal(expected, sent.Delivery.RequiredDirectMessages);
        Assert.Empty(sent.Delivery.BestEffortTargets);
    }

    [Fact]
    public void An_inactive_entry_card_or_an_ordinary_run_has_nothing_to_clear()
    {
        var world = new DungeonDepartureWorld();
        var owner = new CharacterId(1);
        var inactive = world.GiantDragonRun(owner, card: 110, active: false) with { ModeState = new DungeonRunModeState.GiantDragon(110) };

        Assert.Empty(DungeonBuffProjection.ClearFrames(inactive, owner));
        Assert.Empty(DungeonBuffProjection.ClearFrames(world.Run(), owner));
        Assert.Empty(DungeonBuffProjection.ClearFrames(world.GuildRun(partyBuff: null), owner));
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public async Task Delivery_removes_every_member_for_the_timer_and_the_raid_and_only_the_ended_ones_otherwise(
        DungeonDepartureReason reason)
    {
        var world = new DungeonDepartureWorld();
        var run = world.Run();
        var ended = world.InWorld(1, "ended");
        var staying = world.InWorld(2, "staying");
        var bystander = world.InWorld(3, "bystander");
        world.Freeze(run.RunId, ended, staying, bystander);

        await world.Trigger().DepartAsync(new(run.RunId, reason, null,
            [new(ended.CharacterId, ended, Ended: true), new(staying.CharacterId, staying, Ended: false)]), default);

        SelectedSessionIdentity[] remaining = reason is DungeonDepartureReason.ReturnTimer or DungeonDepartureReason.AntonRaidMember
            ? [bystander]
            : [staying, bystander];
        Assert.Equal(remaining, world.Registry.Find(run.RunId));
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    public async Task Cards_are_cancelled_for_every_member_for_the_three_reasons_that_cancel_them_today(
        DungeonDepartureReason reason)
    {
        var world = new DungeonDepartureWorld();
        var run = world.Run();
        var ended = new CharacterId(1);
        var staying = new CharacterId(2);
        world.Cards.Schedule(ended, run.RunId);
        world.Cards.Schedule(staying, run.RunId);

        var trigger = world.Trigger();
        trigger.BeforeWrite(new(run.RunId, reason, null,
            [new(ended, null, Ended: false), new(staying, null, Ended: false)]));
        var cancelsBeforeWrite = reason is DungeonDepartureReason.PartyReturn or DungeonDepartureReason.GiveUp;
        Assert.Equal(cancelsBeforeWrite ? [(ended, run.RunId), (staying, run.RunId)] : [], world.Cards.Cancelled);

        await trigger.DepartAsync(new(run.RunId, reason, null,
            [new(ended, null, Ended: true), new(staying, null, Ended: false)]), default);

        var applies = cancelsBeforeWrite || reason == DungeonDepartureReason.ReturnTimer;
        Assert.Equal(applies ? [(ended, run.RunId), (staying, run.RunId)] : [], world.Cards.Cancelled);
    }

    /// <summary>
    /// L1's two unreachable corners (the end step released others but not the initiator, or released nobody) keep
    /// today's outcome through the member fact alone: a member that did not end keeps its buff and its audience
    /// entry, but its cards are cancelled.
    /// </summary>
    [Fact]
    public async Task A_party_return_member_that_did_not_end_keeps_its_buff_and_audience_but_loses_its_cards()
    {
        var world = new DungeonDepartureWorld();
        var run = world.GuildRun(partyBuff: 7);
        var initiator = world.InWorld(1, "initiator");
        world.Freeze(run.RunId, initiator);
        world.Cards.Schedule(initiator.CharacterId, run.RunId);

        var trigger = world.Trigger();
        var departure = new DungeonDeparture(run.RunId, DungeonDepartureReason.PartyReturn, run,
            [new(initiator.CharacterId, initiator, Ended: false)]);
        trigger.BeforeWrite(departure);
        await trigger.DepartAsync(departure, default);

        Assert.Empty(world.Outbox.Sent);
        Assert.Equal([initiator], world.Registry.Find(run.RunId));
        Assert.Equal([(initiator.CharacterId, run.RunId)], world.Cards.Cancelled);
    }

    /// <summary>Each slice registers its own participant, and the dungeons slice the trigger.</summary>
    [Fact]
    public void The_protocol_module_registers_the_trigger_and_the_three_participants()
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());

        var trigger = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IDungeonDepartureTrigger));
        Assert.Equal(typeof(DungeonDepartureCoordinator), trigger.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, trigger.Lifetime);
        var participants = services.Where(descriptor => descriptor.ServiceType == typeof(IDungeonDepartureParticipant)).ToArray();
        Assert.All(participants, descriptor => Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime));
        Assert.Equal(
            new HashSet<Type> { typeof(DungeonBuffDepartureParticipant), typeof(DungeonCardDepartureParticipant), typeof(DungeonDeliveryDepartureParticipant) },
            participants.Select(descriptor => descriptor.ImplementationType!).ToHashSet());
        Assert.Equal(3, participants.Length);
    }
}

/// <summary>The three real participants over a real frozen audience and session directory.</summary>
internal sealed class DungeonDepartureWorld
{
    private readonly OnlineStateRegistry state;

    public DungeonDepartureWorld()
    {
        Sessions = TestSessions.Directory(out state);
    }

    public Dfo.Server.Application.Sessions.SelectedSessionDomainService Sessions { get; }

    public DungeonRunDeliveryRegistry Registry { get; } = new();

    public CardControl Cards { get; } = new();

    public DepartureOutbox Outbox { get; } = new();

    public DepartureLogger<DungeonDepartureCoordinator> Logger { get; } = new();

    public IDungeonDepartureParticipant[] Participants() =>
    [
        new DungeonDeliveryDepartureParticipant(Registry),
        new DungeonCardDepartureParticipant(Cards),
        new DungeonBuffDepartureParticipant(Registry, Sessions),
    ];

    /// <summary>The coordinator over the real participants, run as one gameplay job as a path would.</summary>
    public IDungeonDepartureTrigger Trigger(params IDungeonDepartureParticipant[] participants) =>
        new InJob(new DungeonDepartureCoordinator(participants.Length == 0 ? Participants() : participants, Outbox, Logger));

    public SelectedSessionIdentity InWorld(int character, string connection) =>
        Sessions.InWorld(state, new AccountId(character), new CharacterId(character), connection);

    public SelectedSessionIdentity Selected(int character, string connection) =>
        Sessions.Selected(state, new AccountId(character), new CharacterId(character), connection);

    public void Freeze(DungeonRunId run, params SelectedSessionIdentity[] sessions) =>
        TestGameplay.Run(() => Registry.Register(run, sessions));

    public DungeonRunState Run(DungeonRunMode? mode = null,
        ImmutableDictionary<CharacterId, GiantDragonEntryCard>? cards = null)
    {
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(3200, 0, 1, 1, cell, cell, 38119, 1,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(38119) })
        {
            Mode = mode ?? DungeonRunMode.Ordinary,
            GiantDragonCardsAtEntry = cards ?? ImmutableDictionary<CharacterId, GiantDragonEntryCard>.Empty,
        };
        return new DungeonRunState(layout, cell, 38119, new HashSet<MazeCell> { cell }, DateTimeOffset.UnixEpoch,
            RunId: new(Guid.NewGuid()), CurrentCellState: new(cell, 38119, 0, 1, [], []));
    }

    public DungeonRunState GuildRun(int? partyBuff) =>
        Run(new DungeonRunMode.GuildDungeon(new(new GuildId(1), 1, GuildDungeonPeriod.At(DateTimeOffset.UnixEpoch)))
        {
            PartyBuffId = partyBuff,
        });

    public DungeonRunState GiantDragonRun(CharacterId owner, int card, bool active) =>
        Run(new DungeonRunMode.GiantDragon(null),
            ImmutableDictionary<CharacterId, GiantDragonEntryCard>.Empty.Add(owner, new(card, active)));

    public void AssertGuildBuffCleared(DepartureOutbox.Registration sent, SelectedSessionIdentity session, int buff)
    {
        Assert.Equal(session.ConnectionId, sent.Connection);
        Assert.Collection(sent.Delivery.RequiredDirectMessages,
            message => Assert.Equal(new CharacterBuffRemoved(buff), message),
            message => Assert.Empty(Assert.IsType<CharacterDungeonBuffs>(message).BuffIds));
        Assert.Empty(sent.Delivery.BestEffortTargets);
    }

    private sealed class InJob(IDungeonDepartureTrigger trigger) : IDungeonDepartureTrigger
    {
        public void BeforeWrite(DungeonDeparture departure) => TestGameplay.Run(() => trigger.BeforeWrite(departure));

        public ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken) =>
            new(TestGameplay.RunAsync(() => trigger.DepartAsync(departure, cancellationToken).AsTask()));
    }

    /// <summary>Card presentations that exist until cancelled; cancelling one that is gone records nothing.</summary>
    internal sealed class CardControl : IDungeonCardPresentationControl
    {
        private readonly HashSet<(CharacterId, DungeonRunId)> scheduled = [];

        public List<(CharacterId, DungeonRunId)> Cancelled { get; } = [];

        public void Schedule(CharacterId character, DungeonRunId run) => scheduled.Add((character, run));

        public void ScheduleAfterSettlement(SelectedSessionIdentity session, DungeonRunId runId) => throw new NotSupportedException();

        public void ScheduleAutoFlip(SelectedSessionIdentity session, DungeonRunId runId) => throw new NotSupportedException();

        public void Cancel(CharacterId characterId, DungeonRunId runId)
        {
            if (scheduled.Remove((characterId, runId))) Cancelled.Add((characterId, runId));
        }
    }
}

/// <summary>Records what is registered for a direct connection; can be told to refuse.</summary>
internal sealed class DepartureOutbox : IGameCommandOutbox
{
    internal sealed record Registration(NetworkConnectionId Connection, GameExplicitMessageDelivery Delivery);

    public List<Registration> Sent { get; } = [];

    public Exception? Refusal { get; set; }

    public ValueTask RegisterExplicitAsync(NetworkConnectionId requiredDirectConnectionId, GameExplicitMessageDelivery delivery,
        CancellationToken cancellationToken)
    {
        if (Refusal is { } refusal) return ValueTask.FromException(refusal);
        Sent.Add(new(requiredDirectConnectionId, delivery));
        return ValueTask.CompletedTask;
    }

    public ValueTask RegisterCmdAsync(NetworkConnectionId connectionId, IGameCmdMessage message, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask RegisterNotiAsync(NetworkConnectionId connectionId, IGameNotiMessage message, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask RegisterBatchAsync(NetworkConnectionContext expectedConnection, IReadOnlyList<IGameServerMessage> messages,
        CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class DepartureLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, Exception? Error, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception, formatter(state, exception)));
}
