using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// What is left of a selected session once the transport of its connection has closed, when its entry did not finish:
/// nothing of it at run time, and only what its entry committed before stopping in storage.
/// </summary>
/// <remarks>
/// <para>
/// The first cases build a half-entered session directly and leave the rest to the disconnect observer alone, so they
/// show what the session departure itself clears. The later cases fail the whole selection command at one entry write,
/// let the command handle the failure, and then close the connection's transport. Whoever cleans up -- the command, or
/// the departure the closed transport triggers -- the end state these cases read is the same, so they hold whichever
/// does it.
/// </para>
/// <para>
/// Deliberately not read: which frames the failing connection itself was sent, which job delivered the town peer's
/// departure notice, and whether the entry writes made before the failed one in the same phase were kept. Those are
/// exactly what moving the cleanup out of the command may change.
/// </para>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionEntryDepartureEndStateTests
{
    // ---- what a session can hold at run time ----------------------------------------------------------------------

    /// <summary>The selected-session directory knows it by account, connection, character or exact identity.</summary>
    private const string Selection = "selection";

    /// <summary>The directory reports it in the world.</summary>
    private const string InWorld = "in-world";

    /// <summary>The online character runtime has a record or a position for it.</summary>
    private const string OnlineRuntime = "online-runtime";

    /// <summary>It is a member of a town area.</summary>
    private const string TownArea = "town-area";

    /// <summary>The character has containers bound.</summary>
    private const string ContainerBinding = "containers";

    /// <summary>It is in the duel lobby's ready set.</summary>
    private const string DuelReady = "duel-ready";

    /// <summary>Its creatures were entered and not since left or discarded.</summary>
    private const string Creatures = "creatures";

    // ---- a half-entered session, left by the disconnect alone ------------------------------------------------------

    [Fact]
    public async Task A_disconnect_leaves_nothing_of_a_session_that_was_selected_but_never_entered_the_world()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);
        await world.RunAsync(() => world.HalfEnter(around.Connection, HalfEntry.Selected));
        Assert.Equal([Selection, ContainerBinding], Held(world, around.Connection));

        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        // It never stood anywhere: there was no position to keep and no peer to tell.
        Assert.Empty(world.Positions.Committed);
        Assert.Empty(TownDepartures(world, around.Peer));
    }

    [Fact]
    public async Task A_disconnect_leaves_nothing_of_a_published_session_whose_entry_did_not_finish()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);
        SelectedSessionIdentity session = null!;
        await world.RunAsync(() => session = world.HalfEnter(around.Connection, HalfEntry.Published));
        Assert.Equal([Selection, InWorld, OnlineRuntime, TownArea, ContainerBinding, Creatures], Held(world, around.Connection));

        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        Assert.Equal((SelectedCharacter, Spawn(world)), Assert.Single(world.Positions.Committed));
        Assert.Equal([session.WireUserId], TownDepartures(world, around.Peer));
    }

    [Fact]
    public async Task A_disconnect_leaves_nothing_of_a_published_duellist_whose_entry_did_not_finish()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);
        await world.RunAsync(() => world.HalfEnter(around.Connection, HalfEntry.PublishedReadyToDuel));
        Assert.Equal([Selection, InWorld, OnlineRuntime, TownArea, ContainerBinding, DuelReady, Creatures],
            Held(world, around.Connection));

        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        Assert.Equal((SelectedCharacter, Spawn(world)), Assert.Single(world.Positions.Committed));
    }

    // ---- a selection that failed, then lost its connection ---------------------------------------------------------

    /// <summary>
    /// A failure before publication: the selection is refused and its connection closed; once that connection is gone
    /// nothing of the session is held, the failed write was rolled back, no spawn was stored and nobody saw it arrive.
    /// </summary>
    [Theory]
    [InlineData("puppets")]
    [InlineData("housing")]
    public async Task A_selection_failing_before_publication_leaves_nothing_once_its_connection_is_gone(string stage)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await AssertFailsAsync(world, around, Failing(stage));
        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        Assert.Contains(stage, world.EntryCommits.RolledBack);
        Assert.DoesNotContain(stage, world.EntryCommits.Committed);
        Assert.DoesNotContain(world.Positions.Committed, stored => stored.Character == SelectedCharacter);
        Assert.DoesNotContain("publish", world.EntryLedger);
        Assert.DoesNotContain(world.Projections.Published, entry => entry.Notification is TownParticipantPublished);
    }

    /// <summary>
    /// A failure before publication but after the inventory lease bound the character's containers: once the
    /// connection is gone the binding is gone too, with everything else, and nobody saw the character arrive.
    /// </summary>
    /// <remarks>
    /// The spawn stored earlier in the same phase is not read: it is kept today, where the preparation commits on its
    /// own, and rolled back once the phase commits as one transaction.
    /// </remarks>
    [Fact]
    public async Task A_selection_failing_before_publication_after_binding_containers_leaves_nothing_once_its_connection_is_gone()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await AssertFailsAsync(world, around, Failing("refill"));
        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        Assert.Contains("refill", world.EntryCommits.RolledBack);
        Assert.DoesNotContain("refill", world.EntryCommits.Committed);
        Assert.DoesNotContain("publish", world.EntryLedger);
        Assert.DoesNotContain(world.Projections.Published, entry => entry.Notification is TownParticipantPublished);
    }

    /// <summary>
    /// A failure after publication: the selection is refused and its connection closed; once that connection is gone
    /// nothing of the session is held. The failed write was rolled back, nothing after it ran, and everything committed
    /// before it stays: the stored spawn, the ruins recovery and each ticket refill. The town peer that saw the character
    /// arrive sees it leave.
    /// </summary>
    [Theory]
    [InlineData(ChannelEntryKind.General)]
    [InlineData(ChannelEntryKind.TotalMatchDuel)]
    public async Task A_selection_failing_after_publication_keeps_what_committed_and_leaves_nothing_once_its_connection_is_gone(
        ChannelEntryKind channel)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await AssertFailsAsync(world, around, Failing("quest") with { Channel = channel });
        await world.DisconnectAsync(around.Connection);
        await world.Xo.SettledAsync();

        AssertNothingHeld(world, around);
        Assert.Equal(["quest"], world.EntryCommits.RolledBack);
        Assert.Equal(["housing", "puppets", "refill", "ruins-recover", "ticket:Southern", "ticket:Tau"],
            world.EntryCommits.Committed.Order(StringComparer.Ordinal));
        Assert.DoesNotContain("pet", world.EntryLedger);
        var stored = world.Positions.Committed.Where(entry => entry.Character == SelectedCharacter).ToArray();
        Assert.NotEmpty(stored);
        Assert.All(stored, entry => Assert.Equal(Spawn(world), entry.Position));

        // The peer saw the arrival, and the departure after it.
        var heard = world.Projections.Published.ToList();
        var arrival = heard.FindIndex(entry => entry.Notification is TownParticipantPublished
            && Audience(entry.Audience).Contains(around.Peer));
        var departure = heard.FindIndex(entry => entry.Notification is SessionCleanupAnnounced announced
            && Audience(entry.Audience).Contains(around.Peer)
            && announced.Notices.Any(notice => notice.Kind == SelectedSessionCleanupNoticeKind.TownDeparture));
        Assert.True(arrival >= 0, "the town peer never saw the character arrive");
        Assert.True(departure > arrival, $"the town peer saw the departure at {departure}, the arrival at {arrival}");
    }

    // ---- the world ------------------------------------------------------------------------------------------------

    /// <summary>
    /// A fresh connection of the selecting account, a town peer in the spawn area and a duellist ready in the lobby,
    /// who must keep what is theirs.
    /// </summary>
    private sealed record Around(NetworkConnectionContext Connection, SelectedSessionIdentity Peer, SelectedSessionIdentity Duelist);

    private static async Task<Around> StandAsync(SessionDepartureHarness world)
    {
        Around around = null!;
        await world.RunAsync(() =>
        {
            var peer = world.Enter(11, "Game:peer", world.Area);
            var duelist = world.Enter(19, "Game:duelist", world.Elsewhere);
            world.Lobby.MarkReady(new(duelist.CharacterId, ListenerPort, duelist));
            around = new Around(world.Connect("Game:next", SelectingAccount), peer, duelist);
        });
        return around;
    }

    /// <summary>An entry whose durable writes are made in their transactions, failing at <paramref name="stage"/>.</summary>
    private static SessionEntryOptions Failing(string stage) => new()
    {
        DurableEntryWrites = true,
        FailAt = stage,
        TicketRefills = ["Tau", "Southern"],
    };

    /// <summary>
    /// Runs the selection, which fails with the injected failure, and reads that the connection's close was asked for.
    /// </summary>
    private static async Task AssertFailsAsync(SessionDepartureHarness world, Around around, SessionEntryOptions entry)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(() => world.SelectAsync(around.Connection, entry: entry));
        await world.Xo.SettledAsync();
        Assert.Contains(Causes(error), cause => cause is InjectedEntryFailure injected && injected.Stage == entry.FailAt);
        Assert.True(world.Xo.CloseRegistered(around.Connection.ConnectionId));
    }

    /// <summary>
    /// Nothing of the selected character is held at run time, its connection's online identity is gone, and the people
    /// around it keep what is theirs.
    /// </summary>
    private static void AssertNothingHeld(SessionDepartureHarness world, Around around)
    {
        Assert.Empty(Held(world, around.Connection));
        Assert.False(world.Users.TryGetByConnection(around.Connection.ConnectionId, out _));
        Assert.True(world.Sessions.IsInWorld(around.Peer));
        Assert.Contains(world.Locations.Find(world.Area)?.Members ?? [], member => member.Session == around.Peer);
        Assert.Contains(world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)), ready => ready.Session == around.Duelist);
    }

    /// <summary>
    /// What the selected character holds at run time, in the order of the list above. Read by account, connection and
    /// character rather than by an exact session, because a failed selection hands no session back.
    /// </summary>
    private static IReadOnlyList<string> Held(SessionDepartureHarness world, NetworkConnectionContext connection)
    {
        var character = SelectedCharacter;
        var held = new List<string>();
        var selected = world.Sessions.Find(SelectingAccount) ?? world.Sessions.FindByConnection(connection.ConnectionId)
            ?? world.Sessions.FindByCharacter(character);
        if (selected is not null || world.Sessions.Snapshot().Any(session => session.CharacterId == character))
            held.Add(Selection);
        if (world.Sessions.TryGetInWorld(character, out _) || (selected is not null && world.Sessions.IsInWorld(selected)))
            held.Add(InWorld);
        if (world.Runtime.PositionOf(character) is not null || world.Runtime.HpPercentOf(character) != 0
            || (selected is not null && (world.Runtime.PositionOf(selected) is not null || world.Runtime.CanStart(selected))))
            held.Add(OnlineRuntime);
        if (world.Locations.Find(character) is not null
            || (world.Locations.Find(world.Area)?.Members ?? []).Any(member => member.CharacterId == character))
            held.Add(TownArea);
        if (Enum.GetValues<InventoryContainerType>().Any(type => world.Containers.FindContainer(character, type) is not null))
            held.Add(ContainerBinding);
        if (world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)).Any(ready => ready.CharacterId == character))
            held.Add(DuelReady);
        if (world.CreatureCalls.Where(call => call.Session.CharacterId == character)
                .GroupBy(call => call.Session)
                .Any(calls => calls.Last().Call == nameof(Dfo.Server.Abstractions.Creatures.ICreatureRuntimeDomainService.Enter)))
            held.Add(Creatures);
        return held;
    }

    /// <summary>The wire user ids <paramref name="peer"/> was told left its town area.</summary>
    private static IReadOnlyList<ushort> TownDepartures(SessionDepartureHarness world, SelectedSessionIdentity peer) =>
    [
        .. world.Projections.Published
            .Where(entry => Audience(entry.Audience).Contains(peer))
            .Select(entry => entry.Notification)
            .OfType<SessionCleanupAnnounced>()
            .SelectMany(announced => announced.Notices)
            .Where(notice => notice.Kind == SelectedSessionCleanupNoticeKind.TownDeparture)
            .Select(notice => notice.UserId),
    ];

    private static CharacterPositionState Spawn(SessionDepartureHarness world)
    {
        var spawn = world.Result.World.Channel.Spawn;
        return new CharacterPositionState(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
    }

    private static IReadOnlyList<SelectedSessionIdentity> Audience(Abstractions.Notifications.NotificationAudience audience) =>
        audience is Abstractions.Notifications.NotificationAudience.TheseSessions sessions ? [.. sessions.Sessions] : [];

    /// <summary>The error and everything it carries, however the command and its work units wrapped it.</summary>
    private static IEnumerable<Exception> Causes(Exception error)
    {
        yield return error;
        IEnumerable<Exception> inner = error is AggregateException aggregate ? aggregate.InnerExceptions
            : error.InnerException is { } one ? [one] : [];
        foreach (var cause in inner)
        foreach (var nested in Causes(cause))
            yield return nested;
    }
}
