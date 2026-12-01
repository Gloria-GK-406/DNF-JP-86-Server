using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Testing;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// RQ-005 at the entries (AC-005) and RQ-007 after a failure (AC-007): when one durable participant fails, only its
/// own write is rolled back; every other participant's effect is committed and its notices delivered, exactly as in
/// a departure that did not fail; and each entry handles the failure as it always has.
/// </summary>
/// <remarks>
/// The failing participant is the position store (<see cref="RecordingPositions.Refusal"/>): it writes, then refuses,
/// so its step rolls back. It hands over no notice, so what everyone else hears must be what they hear when nothing
/// fails; the comparison is against the same world in which the departure succeeds.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionDepartureEntryFailureTests
{
    private static readonly CharacterId PreviousCharacter = new(500);

    [Fact]
    public async Task A_disconnect_whose_position_fails_records_the_failure_and_still_releases_the_online_connection()
    {
        var (ok, okAround) = await SessionDepartureWorlds.WorldAsync();
        var (failed, around) = await SessionDepartureWorlds.WorldAsync();
        await using (ok)
        await using (failed)
        {
            var refusal = Refuse(failed);

            Assert.Null((await DisconnectAsync(ok, okAround.Leaver)).Failure);
            var request = await DisconnectAsync(failed, around.Leaver);

            var failure = Assert.IsType<SessionDepartureFailure>(request.Failure);
            Assert.Same(refusal, Assert.Single(failure.InnerExceptions));
            Assert.False(failed.Users.TryGetByConnection(around.Leaver.ConnectionId, out _));
            AssertOnlyThePositionFailed(ok, okAround, failed, around);
            Assert.Equal(SessionDepartureWorlds.Announced(ok), SessionDepartureWorlds.Announced(failed));
            Assert.Equal(SessionDepartureWorlds.Frames(ok), SessionDepartureWorlds.Frames(failed));
        }
    }

    [Fact]
    public async Task A_return_to_selection_whose_position_fails_closes_the_connection_after_the_others_were_told()
    {
        var (ok, okAround) = await SessionDepartureWorlds.WorldAsync();
        var (failed, around) = await SessionDepartureWorlds.WorldAsync();
        await using (ok)
        await using (failed)
        {
            var refusal = Refuse(failed);

            await ok.ReturnToSelectionAsync(okAround.Leaver);
            var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => failed.ReturnToSelectionAsync(around.Leaver));
            await ok.Xo.SettledAsync();
            await failed.Xo.SettledAsync();

            Assert.Same(refusal, Assert.Single(failure.InnerExceptions));
            Assert.True(failed.Xo.CloseRegistered(around.Leaver.ConnectionId));
            Assert.False(ok.Xo.CloseRegistered(okAround.Leaver.ConnectionId));
            AssertOnlyThePositionFailed(ok, okAround, failed, around);
            Assert.Equal(SessionDepartureWorlds.Announced(ok), SessionDepartureWorlds.Announced(failed));
            // Everyone but the leaver hears what they hear when nothing fails; the leaver's own reply is never sent.
            Assert.Equal(Others(ok, okAround.Leaver), Others(failed, around.Leaver));
        }
    }

    [Fact]
    public async Task A_displacement_whose_position_fails_refuses_the_new_session_and_closes_both_connections()
    {
        var (ok, okAround, okNext) = await DisplacingWorldAsync();
        var (failed, around, next) = await DisplacingWorldAsync();
        await using (ok)
        await using (failed)
        {
            var refusal = Refuse(failed);

            await ok.SelectAsync(okNext);
            var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => failed.SelectAsync(next));
            await ok.Xo.SettledAsync();
            await failed.Xo.SettledAsync();

            Assert.Same(refusal, Assert.Single(error.InnerExceptions));
            Assert.Null(failed.Sessions.Find(SelectingAccount));
            Assert.Null(failed.Sessions.FindByCharacter(SelectedCharacter));
            Assert.True(failed.Xo.CloseRegistered(around.Leaver.ConnectionId));
            Assert.True(failed.Xo.CloseRegistered(next.ConnectionId));
            AssertOnlyThePositionFailed(ok, okAround, failed, around);
            // The departure was announced as when nothing fails; no arrival followed it.
            var departed = SessionDepartureWorlds.Announced(failed);
            Assert.NotEmpty(departed);
            Assert.Equal(SessionDepartureWorlds.Announced(ok).Take(departed.Count), departed);
            Assert.DoesNotContain(failed.Projections.Published, entry => entry.Notification is TownParticipantPublished);
        }
    }

    /// <summary>
    /// AC-007: a departure in which one participant failed, run again, raises nothing, repeats no effect that did
    /// settle and sends no notice that was delivered; the failed write is not retried either, because a failure is
    /// recorded and never compensated.
    /// </summary>
    [Fact]
    public async Task A_departure_run_again_after_a_participant_failed_repeats_nothing()
    {
        var (world, around) = await SessionDepartureWorlds.WorldAsync();
        await using var _ = world;
        Refuse(world);

        await Assert.ThrowsAsync<SessionDepartureFailure>(() => DepartAsync(world, around.Leaver));
        var frames = SessionDepartureWorlds.Frames(world);
        var announced = SessionDepartureWorlds.Announced(world);
        var effects = SessionDepartureWorlds.Effects(world, around);
        world.Positions.Refusal = null;

        await DepartAsync(world, around.Leaver);

        Assert.NotEmpty(announced);
        Assert.Equal(frames, SessionDepartureWorlds.Frames(world));
        Assert.Equal(announced, SessionDepartureWorlds.Announced(world));
        Assert.Equal(effects, SessionDepartureWorlds.Effects(world, around));
        Assert.Empty(world.Positions.Committed);
        Assert.Equal([around.Leaver.CharacterId], world.Positions.RolledBack);
        Assert.Single(TowerStandIn.LeavesOf(world.IllusionTower));
        Assert.Single(TowerStandIn.LeavesOf(world.BossTower));
        Assert.Single(PvpRoomStandIn.DeparturesOf(world.PvpRooms));
        Assert.Single(world.Sinks.Pvp);
    }

    private static InvalidDataException Refuse(SessionDepartureHarness world)
    {
        var refusal = new InvalidDataException("position store refused");
        world.Positions.Refusal = refusal;
        return refusal;
    }

    /// <summary>
    /// The failed world's departure differs from the one that did not fail only in the position: it was written and
    /// rolled back instead of committed. Every other participant's effect is there, committed.
    /// </summary>
    private static void AssertOnlyThePositionFailed(SessionDepartureHarness ok, Surroundings okAround,
        SessionDepartureHarness failed, Surroundings around)
    {
        Assert.Single(ok.Positions.Committed);
        Assert.Empty(failed.Positions.Committed);
        Assert.Equal([around.Leaver.CharacterId], failed.Positions.RolledBack);
        Assert.Equal(WithoutPosition(SessionDepartureWorlds.Effects(ok, okAround)),
            WithoutPosition(SessionDepartureWorlds.Effects(failed, around)));
        Assert.Null(failed.Sessions.StandingOf(around.Leaver));
        Assert.Single(failed.Sinks.Illusion);
        Assert.Single(failed.Sinks.Boss);
        Assert.Single(failed.Sinks.Pvp);
    }

    private static IEnumerable<string> WithoutPosition(IEnumerable<string> effects) =>
        effects.Where(effect => !effect.StartsWith("stored ", StringComparison.Ordinal)
            && !effect.StartsWith("rolled back ", StringComparison.Ordinal));

    private static IEnumerable<SessionDepartureWorlds.Frame> Others(SessionDepartureHarness world, SelectedSessionIdentity leaver) =>
        SessionDepartureWorlds.Frames(world).Where(frame => frame.Connection != leaver.ConnectionId.Value);

    /// <summary>The selecting account's previous session, with everything around it, and a second connection of it.</summary>
    private static async Task<(SessionDepartureHarness World, Surroundings Around, NetworkConnectionContext Next)> DisplacingWorldAsync()
    {
        var world = await SessionDepartureHarness.CreateAsync();
        Surroundings around = null!;
        NetworkConnectionContext next = null!;
        await world.RunAsync(() =>
        {
            around = world.Surround(world.Enter(SelectingAccount, PreviousCharacter, "Game:leaver", world.Area));
            next = world.Connect("Game:next", SelectingAccount);
        });
        return (world, around, next);
    }

    /// <summary>
    /// The disconnect observer, run the way the lifecycle dispatcher runs it, on a request the case can read back:
    /// a departure's failure is that request's failure.
    /// </summary>
    private static async Task<CommandRequestContext> DisconnectAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver)
    {
        CommandRequestContext request = null!;
        var connection = world.ConnectionOf(leaver);
        await world.RunAsync(async () =>
        {
            var observer = ProtocolAlgorithmFixture.Create<OnlineUserConnectionObserver>(world.Users, world.Sessions,
                world.ComposeDeparture(), world.Channels, new StubServerConfigService(), world.Xo.Game,
                ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IClientSettingsDomainService>(),
                    (method, _) => method.Name == nameof(IClientSettingsDomainService.ForgetConnection) ? (true, null) : (false, null)));
            request = new CommandRequestContext.TrustedInternal(new(GameplayCallSource.Lifecycle, GameplayJob.Current!.Value,
                "lifecycle:disconnected")) { DisconnectedLifecycleCleanup = true };
            var context = DomainCommandFixture.Context(Guid.NewGuid(), typeof(DisconnectedLifecycleCommand),
                typeof(OnlineUserConnectionObserver)) with { Request = request };
            await observer.DisconnectedAsync(context, connection, CancellationToken.None);
            await request.DrainOperationsAsync();
        });
        await world.Xo.SettledAsync();
        return request;
    }

    /// <summary>A departure through the command capability, outside any entry.</summary>
    private static async Task DepartAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver)
    {
        try
        {
            await world.RunAsync(async () =>
            {
                var departure = world.ComposeDeparture();
                await SessionDepartureWorlds.RequestAsync(world, leaver, async context =>
                    await departure.DepartAsync(context, leaver, notifyOwner: false, CancellationToken.None));
            });
        }
        finally
        {
            await world.Xo.SettledAsync();
        }
    }
}
