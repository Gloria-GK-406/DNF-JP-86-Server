using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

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

    internal static ValueTask SendAsync(ISelectedSessionDomainService sessions, IGameCommandOutbox outbox,
        SelectedSessionIdentity recipient, CancellationToken ct, params IGameServerMessage[] messages) =>
        sessions.IsInWorld(recipient)
            ? outbox.RegisterExplicitAsync(recipient.ConnectionId, new(messages, []), ct)
            : ValueTask.CompletedTask;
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

internal sealed class StreetAssaultInvitationExpiryTask(IStreetAssaultInvitationDomainService streetAssault,
    ISelectedSessionDomainService sessions, IGameCommandOutbox outbox) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var invitation in streetAssault.RemoveInvalid())
        {
            await StreetAssaultWire.SendAsync(sessions, outbox, invitation.Inviter, ct,
                new StreetAssaultInvitationClosedMessage()).ConfigureAwait(false);
            // The invitee owns window 0xE8, which the type 4 RESPONSE_PEER failure closes in town.
            await StreetAssaultWire.SendAsync(sessions, outbox, invitation.Invitee, ct,
                new ResponsePeerRefusal(StreetAssaultWire.ClosedReason, StreetAssaultWire.PeerType)).ConfigureAwait(false);
        }
        return ScheduledTaskBusinessResult.Success;
    }
}
