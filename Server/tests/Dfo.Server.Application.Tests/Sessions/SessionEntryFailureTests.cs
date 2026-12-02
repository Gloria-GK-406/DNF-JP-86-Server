using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// D9 (spec RQ-007, RQ-009 a and d): a selection that fails once its session is selected undoes nothing of it. It
/// closes the connection and throws; the session stays exactly as the failure left it until the connection's
/// disconnect departs it, and only then are the others told.
/// </summary>
/// <remarks>
/// <see cref="SessionEntryDepartureEndStateTests"/> reads the end state once the connection is gone, which holds
/// whoever cleans up. These cases read the moment between the failure and the disconnect, which is where D9 differs
/// from the compensation the selection used to run.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionEntryFailureTests
{
    /// <summary>
    /// After publication the session stays in the world and in its town area; the town peer heard it arrive and hears
    /// nothing more until the disconnect departs it. Nothing is registered for the failed connection after its close.
    /// </summary>
    [Fact]
    public async Task A_selection_failing_after_publication_departs_nothing_until_its_connection_is_gone()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (peer, next) = await StandAsync(world);

        await AssertFailsAsync(world, next, Failing("quest"));

        var attempt = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.True(world.Sessions.IsInWorld(attempt));
        Assert.Contains(world.Locations.Find(world.Area)?.Members ?? [], member => member.Session == attempt);
        Assert.Contains(world.Projections.Published, entry => entry.Notification is TownParticipantPublished
            && Audience(entry.Audience).Contains(peer));
        Assert.Empty(TownDepartures(world, peer));
        Assert.DoesNotContain("pet", world.EntryLedger);

        await world.DisconnectAsync(next);
        await world.Xo.SettledAsync();

        Assert.Null(world.Sessions.Find(SelectingAccount));
        Assert.False(world.Sessions.IsInWorld(attempt));
        Assert.Equal([attempt.WireUserId], TownDepartures(world, peer));
        Assert.Empty(AfterTheClose(world, next));
    }

    /// <summary>
    /// Before publication the session stays selected, never in the world, until the disconnect releases it; no peer
    /// hears of it either way.
    /// </summary>
    [Fact]
    public async Task A_selection_failing_before_publication_releases_nothing_until_its_connection_is_gone()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (peer, next) = await StandAsync(world);

        await AssertFailsAsync(world, next, Failing("refill"));

        var attempt = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.Equal(next.ConnectionId, attempt.ConnectionId);
        Assert.False(world.Sessions.IsInWorld(attempt));
        Assert.Contains("refill", world.EntryCommits.RolledBack);

        await world.DisconnectAsync(next);
        await world.Xo.SettledAsync();

        Assert.Null(world.Sessions.Find(SelectingAccount));
        Assert.Empty(TownDepartures(world, peer));
        Assert.Empty(AfterTheClose(world, next));
    }

    /// <summary>
    /// The unit that selects the new session fails after selecting it (RQ-009 d): the selection neither departs nor
    /// releases it, and closes the connection; the disconnect releases it.
    /// </summary>
    [Fact]
    public async Task A_failed_selecting_unit_leaves_its_session_selected_until_its_connection_is_gone()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (_, next) = await StandAsync(world);

        await Assert.ThrowsAsync<InvalidOperationException>(() => world.SelectAsync(next, failSelection: true));
        await world.Xo.SettledAsync();

        Assert.True(world.Xo.CloseRegistered(next.ConnectionId));
        var attempt = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.Equal((SelectedCharacter, next.ConnectionId), (attempt.CharacterId, attempt.ConnectionId));
        Assert.False(world.Sessions.IsInWorld(attempt));

        await world.DisconnectAsync(next);
        await world.Xo.SettledAsync();

        Assert.Null(world.Sessions.Find(SelectingAccount));
        Assert.Null(world.Sessions.FindByCharacter(SelectedCharacter));
    }

    // ---- the world ------------------------------------------------------------------------------------------------

    /// <summary>A town peer in the spawn area and a fresh connection of the selecting account.</summary>
    private static async Task<(SelectedSessionIdentity Peer, NetworkConnectionContext Next)> StandAsync(
        SessionDepartureHarness world)
    {
        (SelectedSessionIdentity, NetworkConnectionContext) stood = default;
        await world.RunAsync(() => stood = (world.Enter(11, "Game:peer", world.Area), world.Connect("Game:next", SelectingAccount)));
        return stood;
    }

    private static SessionEntryOptions Failing(string stage) => new()
    {
        DurableEntryWrites = true,
        FailAt = stage,
        TicketRefills = ["Tau", "Southern"],
    };

    /// <summary>The selection throws and asks for its own connection's close; nothing else is closed.</summary>
    private static async Task AssertFailsAsync(SessionDepartureHarness world, NetworkConnectionContext next,
        SessionEntryOptions entry)
    {
        await Assert.ThrowsAnyAsync<Exception>(() => world.SelectAsync(next, entry: entry));
        await world.Xo.SettledAsync();
        Assert.Equal([next.ConnectionId], world.Xo.Recorder.Entries.Where(e => e.IsClose).Select(e => e.Connection.ConnectionId));
    }

    /// <summary>What was registered for <paramref name="connection"/> after its close was.</summary>
    private static IReadOnlyList<object> AfterTheClose(SessionDepartureHarness world, NetworkConnectionContext connection) =>
    [
        .. world.Xo.Recorder.Entries
            .Where(entry => entry.Connection.ConnectionId == connection.ConnectionId)
            .SkipWhile(entry => !entry.IsClose).Skip(1)
            .SelectMany(entry => entry.Messages),
    ];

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

    private static IReadOnlyList<SelectedSessionIdentity> Audience(Abstractions.Notifications.NotificationAudience audience) =>
        audience is Abstractions.Notifications.NotificationAudience.TheseSessions sessions ? [.. sessions.Sessions] : [];
}
