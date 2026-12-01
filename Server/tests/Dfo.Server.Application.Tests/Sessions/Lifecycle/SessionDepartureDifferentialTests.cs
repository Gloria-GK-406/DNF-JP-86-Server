using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ReturnToSelection;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Tests.Outbox;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// The production participants and projections behind the departure coordinator do what the exact cleanup and its
/// delivery do, in the same world: the same domain effects and, connection by connection, the same frames in the same
/// ordered group with the same delivery class.
/// </summary>
/// <remarks>
/// Two identical worlds are built (<see cref="SessionDepartureHarness.Surround"/>). One leaves through the cleanup
/// capability and the delivery the disconnect observer uses; the other through <see cref="ICommandSessionDeparture"/>,
/// which delivers on its own. This is the whole-departure check before the entries are switched over.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionDepartureDifferentialTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_coordinated_departure_matches_the_cleanup_and_its_delivery(bool notifyOwner)
    {
        var (before, beforeAround) = await WorldAsync();
        var (after, afterAround) = await WorldAsync();
        await using (before)
        await using (after)
        {
            Assert.Null(await CleanupAsync(before, beforeAround.Leaver, notifyOwner));
            Assert.Null(await DepartAsync(after, afterAround.Leaver, notifyOwner));

            AssertSame(before, beforeAround, after, afterAround);
            // Not two empty departures: everything the leaver held was released and announced.
            Assert.Single(after.Positions.Committed);
            Assert.Contains(Frames(after), frame => frame.Name == nameof(SessionCleanupAnnounced));
            Assert.Equal(notifyOwner, Frames(after).Any(frame => frame.Name == nameof(ExpertStoreClosedMessage)));
        }
    }

    /// <summary>
    /// D10: a failed participant costs its own effects and the notices it handed over, nothing else. The position
    /// participant hands over no notice, so the two departures still match frame for frame; both roll its write back
    /// and both report it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_failed_durable_participant_costs_only_its_own_effect(bool notifyOwner)
    {
        var (before, beforeAround) = await WorldAsync();
        var (after, afterAround) = await WorldAsync();
        await using (before)
        await using (after)
        {
            var refusal = new InvalidOperationException("position refused");
            before.Positions.Refusal = refusal;
            after.Positions.Refusal = refusal;

            var cleanup = Assert.IsType<SelectedSessionCleanupFailure>(await CleanupAsync(before, beforeAround.Leaver, notifyOwner));
            var departure = Assert.IsType<SessionDepartureFailure>(await DepartAsync(after, afterAround.Leaver, notifyOwner));

            Assert.Same(refusal, Assert.Single(cleanup.InnerExceptions));
            Assert.Same(refusal, Assert.Single(departure.InnerExceptions));
            AssertSame(before, beforeAround, after, afterAround);
            Assert.Empty(after.Positions.Committed);
            Assert.Equal([afterAround.Leaver.CharacterId], after.Positions.RolledBack);
            Assert.Contains(Frames(after), frame => frame.Name == nameof(SessionCleanupAnnounced));
        }
    }

    private static void AssertSame(SessionDepartureHarness before, Surroundings beforeAround,
        SessionDepartureHarness after, Surroundings afterAround)
    {
        Assert.Equal(Effects(before, beforeAround), Effects(after, afterAround));
        Assert.Equal(Frames(before), Frames(after));
        Assert.Equal(Announced(before), Announced(after));
    }

    // ---- the two departures ----------------------------------------------------------------------------------------

    /// <summary>The cleanup and the delivery the disconnect observer hands its plan to, even when the cleanup failed.</summary>
    private static async Task<Exception?> CleanupAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver, bool notifyOwner)
    {
        Exception? failed = null;
        await world.RunAsync(async () =>
        {
            var departure = world.ComposeDeparture();
            await RequestAsync(world, leaver, async context =>
            {
                SelectedSessionCleanupNotificationPlan plan;
                try { plan = await departure.Cleanup.CleanupAsync(context, leaver, notifyOwner); }
                catch (SelectedSessionCleanupFailure failure)
                {
                    failed = failure;
                    plan = failure.NotificationPlan;
                }

                await departure.Delivery.DeliverAsync(plan, CancellationToken.None);
            });
        });
        await world.Xo.SettledAsync();
        return failed;
    }

    /// <summary>The coordinated departure, which delivers what settled itself.</summary>
    private static async Task<Exception?> DepartAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver, bool notifyOwner)
    {
        Exception? failed = null;
        await world.RunAsync(async () =>
        {
            var departure = world.ComposeSessionDeparture();
            await RequestAsync(world, leaver, async context =>
            {
                try { await departure.DepartAsync(context, leaver, notifyOwner, CancellationToken.None); }
                catch (SessionDepartureFailure failure) { failed = failure; }
            });
        });
        await world.Xo.SettledAsync();
        return failed;
    }

    /// <summary>A request holding the selected-session lifecycle capability, as the dispatcher grants it, drained and closed.</summary>
    internal static async Task RequestAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver,
        Func<CommandExecutionContext, Task> body)
    {
        var dispatch = new NetworkDispatchContext(world.ConnectionOf(leaver));
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch, new ReturnToSelectionRequest(GameMessageMetadata.Empty),
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), () => true)
        { SelectedSessionCleanup = CommandSelectedSessionCleanupCapability.SelectedSessionLifecycle };
        try
        {
            await body(new CommandExecutionContext(Guid.NewGuid(), typeof(GameReturnToSelectionCommand),
                typeof(SessionDepartureDifferentialTests)) { Request = request });
        }
        finally
        {
            await request.DrainOperationsAsync();
            request.Close();
        }
    }

    internal static async Task<(SessionDepartureHarness World, Surroundings Around)> WorldAsync()
    {
        var world = await SessionDepartureHarness.CreateAsync();
        Surroundings around = null!;
        await world.RunAsync(() => around = world.Surround(world.Enter(new AccountId(1), new CharacterId(1), "Game:leaver", world.Area)));
        return (world, around);
    }

    // ---- what is compared ------------------------------------------------------------------------------------------

    /// <summary>The domain state a departure leaves behind, by connection and character rather than by object.</summary>
    private static IReadOnlyList<string> Effects(SessionDepartureHarness world, Surroundings around)
    {
        var leaver = around.Leaver;
        return
        [
            $"standing {world.Sessions.StandingOf(leaver)?.Phase}",
            $"selected {world.Sessions.FindByCharacter(leaver.CharacterId)?.ConnectionId}",
            $"runtime {world.Runtime.PositionOf(leaver)}",
            $"town {world.Locations.Find(leaver.CharacterId)?.Area}",
            $"stored {string.Join(";", world.Positions.Committed.Select(entry => $"{entry.Character.Value}@{entry.Position}"))}",
            $"rolled back {string.Join(";", world.Positions.RolledBack.Select(character => character.Value))}",
            $"illusion {Leaves(TowerStandIn.LeavesOf(world.IllusionTower))} sinks {string.Join(";", world.Sinks.Illusion.Select(action => action.Changed))}",
            $"boss {Leaves(TowerStandIn.LeavesOf(world.BossTower))} sinks {string.Join(";", world.Sinks.Boss.Select(action => action.Changed))}",
            $"duel {string.Join(";", PvpRoomStandIn.DeparturesOf(world.PvpRooms).Select(entry => $"{Leaves([entry.Leave])}/{entry.Reason}"))} " +
                $"sinks {string.Join(";", world.Sinks.Pvp.Select(departure => departure.Kind))}",
            $"ready {world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)).Any(ready => ready.CharacterId == leaver.CharacterId)}",
            $"party {world.Parties.KeyOf(leaver.CharacterId).Kind} " +
                $"remaining {string.Join(";", (world.Parties.FindByKey(world.Parties.KeyOf(around.PartyMember.CharacterId)) as PartyMembershipSnapshot)?.Members.Select(member => member.CharacterId.Value) ?? [])}",
            $"store {world.Stores.HasOpenStore(leaver.CharacterId)} visiting {world.Stores.Visiting(around.Visitor) is not null}",
            $"conversation {world.Conversations.Find(around.Conversation) is not null}",
            $"container {world.Containers.FindContainer(leaver.CharacterId, InventoryContainerType.Main) is not null}",
            $"connection {world.Users.TryGetByConnection(leaver.ConnectionId, out _)}",
        ];

        static string Leaves(IEnumerable<Leave> leaves) =>
            string.Join(";", leaves.Select(leave => $"{leave.Session.ConnectionId}/{leave.Disconnected}/{leave.InTransaction}"));
    }

    internal sealed record Frame(string Connection, string Name, int? Group, int? Sequence, OutboundDelivery Delivery, OutboundOutcome? Outcome);

    /// <summary>Every entry registered, in order: its connection, its frames, its place in its ordered group and its delivery.</summary>
    internal static IReadOnlyList<Frame> Frames(SessionDepartureHarness world)
    {
        var groups = new List<OutboundOrderGroup>();
        return [.. world.Xo.Recorder.Entries.Select(entry => new Frame(
            entry.Connection.ConnectionId.Value,
            string.Join(",", entry.Messages.Select(message => message is XoProjected projected ? projected.Notification : message.GetType().Name)),
            entry.Order is { } order ? GroupOf(order.Group) : null,
            entry.Order?.Sequence,
            entry.Delivery,
            world.Xo.Observer.OutcomeOf(entry)))];

        int GroupOf(OutboundOrderGroup group)
        {
            var index = groups.IndexOf(group);
            if (index >= 0) return index;
            groups.Add(group);
            return groups.Count - 1;
        }
    }

    /// <summary>What was projected to whom, with the notices a cleanup announcement carries.</summary>
    internal static IReadOnlyList<string> Announced(SessionDepartureHarness world) =>
    [
        .. world.Projections.Published.Select(entry => $"{Audience(entry.Audience)} {entry.Notification.GetType().Name}" +
            (entry.Notification is SessionCleanupAnnounced announced
                ? " " + string.Join(";", announced.Notices.Select(notice => $"{notice.Kind}:{notice.UserId}"))
                : "")),
    ];

    private static string Audience(NotificationAudience audience) => audience switch
    {
        NotificationAudience.TheseSessions sessions => "sessions " + string.Join(";", sessions.Sessions.Select(session => session.ConnectionId.Value)),
        NotificationAudience.TheseCharacters characters => "characters " + string.Join(";", characters.CharacterIds.Select(id => id.Value)),
        var other => other.GetType().Name,
    };
}
