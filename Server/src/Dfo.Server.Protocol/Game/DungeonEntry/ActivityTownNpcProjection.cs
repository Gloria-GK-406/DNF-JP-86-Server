using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.DungeonEntry;

internal sealed record ActivityNpcDisplayMessage(bool Visible, TownNpcPlacement Placement)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => GameProtocol.ActivityNpcDisplayType;

    internal override byte[] EncodeBody()
    {
        var direction = Placement.FacesLeft ? "left" : "right";
        var position = Placement.Position;
        var definition = FormattableString.Invariant(
            $"[map]{Placement.TownId} {Placement.AreaId}[/map][npc]{position.NpcId} `{direction}` {position.X} {position.Y} 0[/npc]");
        var body = new byte[5 + Encoding.ASCII.GetByteCount(definition)];
        body[0] = Visible ? (byte)1 : (byte)2;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), body.Length - 5);
        Encoding.ASCII.GetBytes(definition.AsSpan(), body.AsSpan(5));
        return body;
    }
}

internal sealed class ActivityTownNpcProjection(IActivityTownNpcDomainService visibility,
    IOnlineCharacterRuntimeDomainService onlineCharacters) : IManagedEventClientParticipant, INotificationHandler<TownAreaEntered>
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        (ManagedEventClientAnchor Anchor, byte Town, byte Area, int? ChangedEventId)? anchor = context switch
        {
            ManagedEventClientContext.Entry { Snapshot.World.Channel.Spawn: { IsTransient: false } spawn }
                => (ManagedEventClientAnchor.EntryAfterSchedules, spawn.TownId, spawn.AreaId, null),
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
                when onlineCharacters.StandingOf(context.Session) is { Position: var current }
                => (ManagedEventClientAnchor.RefreshTail, current.TownId, current.AreaId, change.EventId),
            ManagedEventClientContext.TownReturn { OwnState: true }
                when onlineCharacters.StandingOf(context.Session) is { Position: var returned }
                => (ManagedEventClientAnchor.AfterTownReturn, returned.TownId, returned.AreaId, null),
            _ => null,
        };
        if (anchor is not { } point) return [];
        var frames = await RoomFramesAsync(point.Town, point.Area, point.ChangedEventId, context.At, ct).ConfigureAwait(false);
        return frames.Count == 0 ? [] : [new(point.Anchor, frames)];
    }

    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        TownAreaEntered arrival, CancellationToken ct)
    {
        if (recipient.ExpectedSession is not { } session
            || onlineCharacters.StandingOf(session)?.Position is not { TownId: var town, AreaId: var area }
            || town != arrival.TownId || area != arrival.AreaId)
            return [];
        return await RoomFramesAsync(town, area, changedEventId: null, at: null, ct).ConfigureAwait(false);
    }

    private async ValueTask<IReadOnlyList<GameStateSynchronizationMessage>> RoomFramesAsync(byte townId, byte areaId,
        int? changedEventId, DateTimeOffset? at, CancellationToken ct)
    {
        var displays = await visibility.ReadDisplaysAsync(townId, areaId, changedEventId, at, ct).ConfigureAwait(false);
        List<GameStateSynchronizationMessage> frames = [];
        foreach (var display in displays)
        {
            // Replace any prior placement so repeated synchronization cannot accumulate NPCs.
            frames.Add(new ActivityNpcDisplayMessage(false, display.Placement));
            if (display.Visible)
                frames.Add(new ActivityNpcDisplayMessage(true, display.Placement));
        }
        return frames;
    }
}
