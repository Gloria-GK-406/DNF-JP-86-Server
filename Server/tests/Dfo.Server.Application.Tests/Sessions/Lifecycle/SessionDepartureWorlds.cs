using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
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
/// A <see cref="SessionDepartureHarness"/> world around one leaver (<see cref="SessionDepartureHarness.Surround"/>),
/// the request a departure runs on, and what a departure left behind read back by value.
/// </summary>
internal static class SessionDepartureWorlds
{
    /// <summary>A request holding the selected-session lifecycle capability, as the dispatcher grants it, drained and closed.</summary>
    public static async Task RequestAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver,
        Func<CommandExecutionContext, Task> body)
    {
        var dispatch = new NetworkDispatchContext(world.ConnectionOf(leaver));
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch, new ReturnToSelectionRequest(GameMessageMetadata.Empty),
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), () => true)
        { SelectedSessionCleanup = CommandSelectedSessionCleanupCapability.SelectedSessionLifecycle };
        try
        {
            await body(new CommandExecutionContext(Guid.NewGuid(), typeof(GameReturnToSelectionCommand),
                typeof(SessionDepartureWorlds)) { Request = request });
        }
        finally
        {
            await request.DrainOperationsAsync();
            request.Close();
        }
    }

    public static async Task<(SessionDepartureHarness World, Surroundings Around)> WorldAsync()
    {
        var world = await SessionDepartureHarness.CreateAsync();
        Surroundings around = null!;
        await world.RunAsync(() => around = world.Surround(world.Enter(new AccountId(1), new CharacterId(1), "Game:leaver", world.Area)));
        return (world, around);
    }

    // ---- what is read back -----------------------------------------------------------------------------------------

    /// <summary>The domain state a departure leaves behind, by connection and character rather than by object.</summary>
    public static IReadOnlyList<string> Effects(SessionDepartureHarness world, Surroundings around)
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
    public static IReadOnlyList<Frame> Frames(SessionDepartureHarness world)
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
    public static IReadOnlyList<string> Announced(SessionDepartureHarness world) =>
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
