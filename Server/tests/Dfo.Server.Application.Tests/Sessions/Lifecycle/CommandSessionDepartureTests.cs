using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using static Dfo.Server.Application.Tests.Sessions.Lifecycle.SessionDepartureCoordinatorTests;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>The command capability keeps the selected-session lifecycle gate and fixes the footprint at sampling.</summary>
[Trait("Category", "Unit")]
public sealed class CommandSessionDepartureTests
{
    private static readonly SelectedSessionIdentity Peer = Session(2);

    private static CommandExecutionContext Context(bool permitted = true)
    {
        var dispatch = new NetworkDispatchContext(new(Leaver.ConnectionId, NetworkEndpointKind.Game, 10011));
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch,
            new Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterRequest(GameMessageMetadata.Empty, 0),
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), () => true)
        {
            SelectedSessionCleanup = permitted
                ? CommandSelectedSessionCleanupCapability.SelectedSessionLifecycle
                : CommandSelectedSessionCleanupCapability.None,
        };
        return new(Guid.NewGuid(), typeof(CommandSessionDepartureTests), typeof(CommandSessionDepartureTests)) { Request = request };
    }

    [Fact]
    public async Task A_departure_runs_and_leaves_its_request_finished()
    {
        var world = new Departures();
        var departure = new CommandSessionDeparture(world.Coordinator(Step.In(SessionDepartureSlots.Party, world.Notify("party"))));

        await TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            var result = await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);
            Assert.Equal("party", Assert.IsType<Notice>(Assert.Single(result.Notices)).Name);
            Assert.Null(context.Request!.Failure);
            context.Request.DemandFinished();
        });
    }

    [Fact]
    public async Task The_footprint_owns_exactly_the_sessions_sampled()
    {
        var world = new Departures();
        var foreign = Session(4);
        var owned = new Participant(SessionDepartureSlots.BossTower, capture =>
        {
            capture.Affects(Peer);
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(context =>
            {
                context.Footprint.DemandActive(Leaver);
                context.Footprint.DemandActive(Peer);
                context.Notify(new Notice("owned"));
                return ValueTask.CompletedTask;
            }));
        });
        var stray = Step.In(SessionDepartureSlots.GeneralRuntime, context =>
        {
            context.Footprint.DemandActive(foreign);
            context.Notify(new Notice("stray"));
            return ValueTask.CompletedTask;
        });
        var departure = new CommandSessionDeparture(world.Coordinator(owned, stray));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            await Assert.ThrowsAsync<SessionDepartureFailure>(() =>
                departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None).AsTask());
            Assert.NotNull(context.Request!.Failure);
        }));

        Assert.Equal("owned", Assert.IsType<Notice>(Assert.Single(world.Delivered!)).Name);
    }

    [Fact]
    public async Task Without_the_lifecycle_permission_nothing_is_sampled()
    {
        var world = new Departures();
        var sampled = 0;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.Party, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(Context(permitted: false), Leaver, notifyOwner: true, CancellationToken.None).AsTask())));

        Assert.Equal(0, sampled);
        Assert.Empty(world.Log);
    }
}
