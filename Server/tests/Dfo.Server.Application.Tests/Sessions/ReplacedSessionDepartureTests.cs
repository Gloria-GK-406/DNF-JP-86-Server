using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// A selection that replaces a session lets that session leave on its own: what the departure committed stays
/// committed when the new session's selection fails afterwards, and the failure is handled as it always was.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ReplacedSessionDepartureTests
{
    private static readonly CharacterId PreviousCharacter = new(500);

    [Fact]
    public async Task A_cross_connection_displacement_keeps_the_stored_position_when_the_selection_then_fails()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await StandAsync(world);
        NetworkConnectionContext next = null!;
        await world.RunAsync(() => next = world.Connect("Game:next", SelectingAccount));

        await Assert.ThrowsAsync<InvalidOperationException>(() => world.SelectAsync(next, failSelection: true));
        await world.Xo.SettledAsync();

        AssertDepartedAndRefused(world, leaver, peer);
        Assert.True(world.Xo.CloseRegistered(leaver.ConnectionId));
        Assert.True(world.Xo.CloseRegistered(next.ConnectionId));
    }

    [Fact]
    public async Task A_same_connection_switch_keeps_the_stored_position_when_the_selection_then_fails()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await StandAsync(world);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => world.SelectAsync(world.ConnectionOf(leaver), failSelection: true));
        await world.Xo.SettledAsync();

        AssertDepartedAndRefused(world, leaver, peer);
        Assert.True(world.Xo.CloseRegistered(leaver.ConnectionId));
    }

    /// <summary>The account's previous session in the shared area, with a peer there to hear it leave.</summary>
    private static async Task<(SelectedSessionIdentity Leaver, SelectedSessionIdentity Peer)> StandAsync(
        SessionDepartureHarness world)
    {
        (SelectedSessionIdentity, SelectedSessionIdentity) stood = default;
        await world.RunAsync(() => stood = (
            world.Enter(SelectingAccount, PreviousCharacter, "Game:leaver", world.Area),
            world.Enter(11, "Game:peer", world.Area)));
        return stood;
    }

    private static void AssertDepartedAndRefused(SessionDepartureHarness world, SelectedSessionIdentity leaver,
        SelectedSessionIdentity peer)
    {
        // The departure's own transaction committed the position; the failed selection rolled nothing of it back.
        var stored = Assert.Single(world.Positions.Committed);
        Assert.Equal(leaver.CharacterId, stored.Character);
        Assert.Equal(new CharacterPositionState(world.Area.TownId, world.Area.AreaId, 120, 240, 0), stored.Position);
        Assert.Empty(world.Positions.RolledBack);
        Assert.Null(world.Sessions.StandingOf(leaver));

        // The peer was told of the departure, and of no arrival.
        Assert.Contains(world.Projections.Published, entry => entry.Notification is SessionCleanupAnnounced
            && entry.Audience is Abstractions.Notifications.NotificationAudience.TheseSessions sessions
            && sessions.Sessions.SequenceEqual([peer]));
        Assert.DoesNotContain(world.Projections.Published,
            entry => entry.Notification is Protocol.Game.TownProjection.TownParticipantPublished);

        // The new session was released.
        Assert.Null(world.Sessions.Find(SelectingAccount));
        Assert.Null(world.Sessions.FindByCharacter(SelectedCharacter));
    }
}
