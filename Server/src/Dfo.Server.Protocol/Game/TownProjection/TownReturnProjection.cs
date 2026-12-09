using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.TownProjection;

/// <summary>
/// The frames that return a character to town, and the managed-event prefix for an area crossing.
/// </summary>
/// <remarks>
/// Two things arrive here from two directions and mean the same thing: cancelling out of the
/// dungeon-selection screen, and walking out of a finished dungeon. The reference server routes
/// both through one handler; this server keeps the two commands apart, because they are two
/// commands, but the projection behind them has to be one thing. Written twice it would drift, and
/// the failure would look like "returning to town works from the gate and not from the dungeon" --
/// which is the shape of the defect this was extracted while fixing.
/// <para>
/// The area comes from where the character is standing rather than from the channel's spawn point.
/// A player who walked to the dungeon gate and came back should be at the gate; projecting the
/// spawn would carry them across town for pressing a button.
/// </para>
/// <para>
/// Callers supply the current position from the service that owns it. Managed event
/// participants use the exact session and current character snapshot to add their frames
/// after the town projection.
/// </para>
/// </remarks>
internal sealed class TownReturnProjection(ManagedEventClientProjection managedEvents)
{
    /// <summary>The user's state byte for standing in a town, which is where this puts them.</summary>
    internal const byte StandingInTown = 0x00;

    internal async ValueTask<IReadOnlyList<IGameServerMessage>> BeforeAreaArrivalAsync(
        SelectedSessionIdentity session, DateTimeOffset at, byte townId, byte areaId, CancellationToken ct) =>
        (await managedEvents.ComposeAsync(new ManagedEventClientContext.TownAreaEntering(session, at, townId, areaId), ct)
            .ConfigureAwait(false)).At(ManagedEventClientAnchor.BeforeTownAreaArrival);

    /// <param name="ownState">
    /// Whether the frames open with the character's own USER_STATE 0. A dungeon return does; leaving a duel room does
    /// not (upstream <c>PublishTownReturnAsync</c>: USER_AREA, then the area roster), its state 0 going to the lobby.
    /// </param>
    public async ValueTask<IReadOnlyList<IGameServerMessage>> FramesAsync(
        SelectedSessionIdentity session,
        SelectCharacterResult result,
        CharacterPositionState position,
        CancellationToken cancellationToken,
        IReadOnlyList<TownParticipantEntryState>? visiblePeers = null,
        bool ownState = true)
    {
        var frames = FramesWithState(session, result, position, visiblePeers);
        var townFrames = ownState ? frames : [.. frames.Skip(1)];
        if (result.Events is null) return townFrames;

        var activityFrames = await managedEvents.ComposeAsync(
            new ManagedEventClientContext.TownReturn(session, result, ownState), cancellationToken).ConfigureAwait(false);
        return [.. townFrames, .. activityFrames.At(ManagedEventClientAnchor.AfterTownReturn)];
    }

    private static IReadOnlyList<IGameServerMessage> FramesWithState(
        SelectedSessionIdentity session,
        SelectCharacterResult result,
        CharacterPositionState position,
        IReadOnlyList<TownParticipantEntryState>? visiblePeers)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(position);

        var spawn = result.World.Channel.Spawn with
        {
            TownId = position.TownId,
            AreaId = position.AreaId,
            X = position.X,
            Y = position.Y,
            Direction = position.Direction,
        };

        if (visiblePeers is null || visiblePeers.Count == 0)
        {
            return
            [
                new UserStateNotification(session.WireUserId, StandingInTown),
                new UserAreaNotification(session.WireUserId, spawn, position.AreaId),
                new AreaUsersNotification(
                    position.TownId,
                    position.AreaId,
                    [new AreaUserPresence(
                        session.WireUserId,
                        position.X,
                        position.Y,
                        position.Direction,
                        spawn.AreaState)]),
            ];
        }

        var participant = Participant(result, position);

        return
        [
            new UserStateNotification(session.WireUserId, StandingInTown),
            new UserAreaNotification(session.WireUserId, participant.Spawn, position.AreaId),
            .. TownPresenceMessages.ForNewcomer(new TownPresenceSynchronizationState(
                position.TownId,
                position.AreaId,
                participant,
                visiblePeers ?? [])),
        ];
    }

    public static TownParticipantEntryState Participant(
        SelectCharacterResult result,
        CharacterPositionState position)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(position);

        var equipment = result.CharacterInventory.Containers
            .SingleOrDefault(value => value.ContainerType == InventoryContainerType.Equipment)
            ?.Items ?? [];
        return new TownParticipantEntryState(
            result.Character,
            result.CharacterEntry.Public,
            equipment,
            result.CharacterEntry.Features.Pets,
            result.World.Channel.Spawn with
            {
                TownId = position.TownId,
                AreaId = position.AreaId,
                X = position.X,
                Y = position.Y,
                Direction = position.Direction,
            });
    }
}
