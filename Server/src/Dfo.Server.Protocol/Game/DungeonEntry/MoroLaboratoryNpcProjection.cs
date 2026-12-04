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

internal sealed class MoroLaboratoryNpcProjection(IMoroLaboratoryTownNpcDomainService visibility,
    IOnlineCharacterRuntimeDomainService onlineCharacters) : IManagedEventClientParticipant, INotificationHandler<TownAreaEntered>
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        (ManagedEventClientAnchor Anchor, byte Town, byte Area)? anchor = context switch
        {
            ManagedEventClientContext.Entry { Snapshot.World.Channel.Spawn: { IsTransient: false } spawn }
                => (ManagedEventClientAnchor.EntryAfterSchedules, spawn.TownId, spawn.AreaId),
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
                when change.EventId == MoroLaboratory.EventId && onlineCharacters.StandingOf(context.Session) is { Position: var current }
                => (ManagedEventClientAnchor.RefreshTail, current.TownId, current.AreaId),
            ManagedEventClientContext.TownReturn { OwnState: true }
                when onlineCharacters.StandingOf(context.Session) is { Position: var returned }
                => (ManagedEventClientAnchor.AfterTownReturn, returned.TownId, returned.AreaId),
            _ => null,
        };
        if (anchor is not { } point) return [];
        var frames = await RoomFramesAsync(point.Town, point.Area, context.At, ct).ConfigureAwait(false);
        return frames.Count == 0 ? [] : [new(point.Anchor, frames)];
    }

    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        TownAreaEntered arrival, CancellationToken ct)
    {
        if (recipient.ExpectedSession is not { } session
            || onlineCharacters.StandingOf(session)?.Position is not { TownId: var town, AreaId: var area }
            || town != arrival.TownId || area != arrival.AreaId)
            return [];
        return await RoomFramesAsync(town, area, at: null, ct).ConfigureAwait(false);
    }

    private async ValueTask<IReadOnlyList<GameStateSynchronizationMessage>> RoomFramesAsync(byte townId, byte areaId,
        DateTimeOffset? at, CancellationToken ct)
    {
        if (await visibility.ReadDisplayAsync(townId, areaId, at, ct).ConfigureAwait(false) is not { } display)
            return [];
        // Replace any prior placement so entering or refreshing the room cannot accumulate NPCs.
        var remove = new ActivityNpcDisplayMessage(false, display.Placement);
        return display.Visible ? [remove, new ActivityNpcDisplayMessage(true, display.Placement)] : [remove];
    }
}
