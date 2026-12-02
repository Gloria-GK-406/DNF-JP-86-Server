using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Protocol.Game.StreetAssault;

namespace Dfo.Server.Protocol.Game.Party;

internal static class StreetAssaultWire
{
    internal const byte PeerType = 4;
    internal const byte ClosedReason = 0x85;

    internal static byte[] Peer(ushort peer)
    {
        var body = new byte[3];
        BinaryPrimitives.WriteUInt16LittleEndian(body, peer);
        body[2] = PeerType;
        return body;
    }
}

internal sealed record StreetAssaultInvitationMessage(ushort Inviter) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultInvitation;
}

internal sealed record StreetAssaultWaitingMessage(ushort Invitee) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultWaiting;
}

internal sealed record StreetAssaultInvitationClosedMessage : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameRequestPeerRefusal;
}

internal sealed class StreetAssaultInvitationEncoder : GameNotiMessageEncoder<StreetAssaultInvitationMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultInvitationMessage message) =>
        OnePayload(message, StreetAssaultWire.Peer(message.Inviter));
}

internal sealed class StreetAssaultWaitingEncoder : GameNotiMessageEncoder<StreetAssaultWaitingMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultWaitingMessage message) =>
        OnePayload(message, StreetAssaultWire.Peer(message.Invitee));
}

internal sealed class StreetAssaultInvitationClosedEncoder : GameCmdMessageEncoder<StreetAssaultInvitationClosedMessage>
{
    // A21 REQUEST_PEER failure dispatches type 4 to the Assault reader, which consumes the u32 tail.
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultInvitationClosedMessage message) =>
        OnePayload(message, new byte[] { 0, StreetAssaultWire.ClosedReason, StreetAssaultWire.PeerType, 0, 0, 0, 0 });
}

/// <summary>How both sides are told an invitation closed without becoming a battle.</summary>
internal static class StreetAssaultInvitationClosure
{
    internal static async ValueTask PublishAsync(ICommandProjections projections, StreetAssaultInvitation invitation,
        CancellationToken ct)
    {
        await StreetAssaultParticipantDelivery.PublishAsync(projections, [invitation.Inviter],
            [new StreetAssaultInvitationClosedMessage()], ct).ConfigureAwait(false);
        // The invitee owns window 0xE8, which the type 4 RESPONSE_PEER failure closes in town.
        await StreetAssaultParticipantDelivery.PublishAsync(projections, [invitation.Invitee],
            [new ResponsePeerRefusal(StreetAssaultWire.ClosedReason, StreetAssaultWire.PeerType)], ct).ConfigureAwait(false);
    }
}

/// <summary>Closes the invitations that stopped being usable: their thirty seconds ran out, or a side moved, joined a
/// party, took a seat or a trade.</summary>
/// <remarks>An invitation whose side's session left was withdrawn in the departure.</remarks>
internal sealed class StreetAssaultInvitationExpiryTask(IStreetAssaultInvitationDomainService streetAssault,
    ICommandProjections projections) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var invitation in streetAssault.RemoveInvalid())
            await StreetAssaultInvitationClosure.PublishAsync(projections, invitation, ct).ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}

/// <summary>An invitation withdrawn by a side's departure is announced as one that expired; the leaver is gone by then.</summary>
internal sealed class StreetAssaultInvitationDepartureNoticeProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<StreetAssaultInvitationDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.General;

    protected override async ValueTask ProjectAsync(IReadOnlyList<StreetAssaultInvitationDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await StreetAssaultInvitationClosure.PublishAsync(projections, notice.Invitation, cancellationToken).ConfigureAwait(false);
    }
}
