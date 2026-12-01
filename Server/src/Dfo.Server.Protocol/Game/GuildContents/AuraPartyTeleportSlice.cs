using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.GuildContents;

public sealed record PartyTeleportConfirmRequest(GameMessageMetadata Metadata, bool? Accepted) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GamePartyTeleportConfirm;
}

internal sealed class PartyTeleportConfirmDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new PartyTeleportConfirmRequest(metadata, body switch { [0] => false, [1] => true, _ => null });
}

public sealed record GamePartyTeleportConfirmCommand(NetworkDispatchContext Dispatch, PartyTeleportConfirmRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

public sealed class PartyTeleportConfirmHandler(ICommandBus commands)
    : ClientMessageHandler<PartyTeleportConfirmRequest>, IProtocolCommandMessageHandler<GamePartyTeleportConfirmCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PartyTeleportConfirmRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GamePartyTeleportConfirmCommand(context, message), ct).ConfigureAwait(false);
}

internal enum AuraPartyTeleportStage : byte { Waiting, Completed, Declined, Cancelled }

internal sealed record AuraPartyTeleportStatus(AuraPartyTeleportInvitation Invitation, AuraPartyTeleportStage Stage,
    ushort RefusingWireUserId = ushort.MaxValue) : IGameNotiMessage, INotification<AuraPartyTeleportStatus>
{
    public ServerMessageType MessageType => ServerMessageType.GamePartyTeleportStatus;
}

internal sealed class AuraPartyTeleportStatusHandler : INotificationHandler<AuraPartyTeleportStatus>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        AuraPartyTeleportStatus status, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([status]);
}

internal sealed class AuraPartyTeleportStatusEncoder : GameNotiMessageEncoder<AuraPartyTeleportStatus>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AuraPartyTeleportStatus message)
    {
        var body = new byte[30];
        var invitation = message.Invitation;
        body[0] = invitation.Target.TownId;
        body[1] = (byte)message.Stage;
        body[2] = (byte)PartyTeleportSource.Aura;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), invitation.LeaderSlot);
        for (var slot = 0; slot < 8; slot++)
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(5 + slot * 3), ushort.MaxValue);
        foreach (var member in invitation.Members)
        {
            var offset = 5 + member.Slot * 3;
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(offset), member.Character.WireUserId);
            // A21 indexes these by slot; the candidate uses the reference member states 0/1/2.
            body[offset + 2] = member.Character.WireUserId == message.RefusingWireUserId ? (byte)0
                : member.Accepted ? (byte)1 : (byte)2;
        }
        return OnePayload(message, body);
    }
}

internal static class AuraPartyTeleportDelivery
{
    public static async ValueTask PublishAsync(ICommandProjections projections,
        AuraPartyTeleportStatus status, CancellationToken ct)
    {
        var audience = new NotificationAudience.TheseCharacters(
            status.Invitation.Members.Select(member => member.Character.CharacterId).ToArray());
        _ = await projections.ProjectAsync(audience, status, ct).ConfigureAwait(false);
    }
}

/// <summary>Cancels the invitations that stopped being usable: their ten seconds ran out, the party changed or a member moved.</summary>
/// <remarks>An invitation waiting on a member whose session left was cancelled in the departure.</remarks>
internal sealed class AuraPartyTeleportExpiryTask(IAuraPartyTeleportDomainService aura,
    ICommandProjections projections) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var invitation in aura.RemoveInvalid())
            await AuraPartyTeleportDelivery.PublishAsync(projections,
                new(invitation, AuraPartyTeleportStage.Cancelled), ct).ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}

/// <summary>An invitation a member's departure cancelled is announced to the party as one the expiry task cancelled.</summary>
internal sealed class AuraPartyTeleportDepartureNoticeProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<AuraPartyTeleportDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.General;

    protected override async ValueTask ProjectAsync(IReadOnlyList<AuraPartyTeleportDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await AuraPartyTeleportDelivery.PublishAsync(projections,
                new(notice.Invitation, AuraPartyTeleportStage.Cancelled), cancellationToken).ConfigureAwait(false);
    }
}
