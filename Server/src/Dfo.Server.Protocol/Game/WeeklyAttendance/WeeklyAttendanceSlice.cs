using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
namespace Dfo.Server.Protocol.Game.WeeklyAttendance;

internal static class WeeklyAttendancePayloadCodec
{
    public static byte[] Attendance(WeeklyAttendanceState state)
    {
        // A21 VA009A9B90 reads 450 bytes; bonus selectors and unconfirmed fields retain zero.
        var body=new byte[450];
        if (!state.Active) return body;
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4),checked((uint)state.AttendanceCount));
        foreach (var (no,index) in state.ClaimedAttendance.Take(20).Select((no,i)=>(no,i))) body[0x198+index]=checked((byte)no);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(0x1B0),checked((uint)state.RecommendedClears));
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(0x1BC),checked((uint)state.CurrentAttendanceNo));
        body[0x1C0]=state.CanClaim ? (byte)1 : (byte)0;
        return body;
    }
    public static WeeklyAttendanceRequest Decode(GameMessageMetadata metadata,ReadOnlySpan<byte> body) => body.Length==14
        ? new(metadata,body.ToArray()) : throw new InvalidDataException("TOTAL_ATTENDANCE_CHECK requires exactly 14 opaque bytes.");
}
internal sealed record WeeklyAttendanceStateMessage(WeeklyAttendanceState State) : GameStateSynchronizationMessage,IGameNotiMessage
{ internal override ushort Type=>0x042D;internal override byte[] EncodeBody()=>WeeklyAttendancePayloadCodec.Attendance(State); }
public sealed record WeeklyAttendanceRequest(GameMessageMetadata Metadata,byte[] Opaque) : IClientNetworkMessage
{ public ClientMessageType MessageType=>ClientMessageType.GameWeeklyAttendance; }
internal sealed class WeeklyAttendanceDecoder : IGameMessageDecoder
{ public IClientNetworkMessage? Decode(GameMessageMetadata metadata,ReadOnlySpan<byte> body)=>WeeklyAttendancePayloadCodec.Decode(metadata,body); }
public sealed record WeeklyAttendanceResponse(uint Result) : IGameCmdMessage
{ public ServerMessageType MessageType=>ServerMessageType.GameStateSynchronization; internal ushort Type=>0x0441; }
internal sealed class WeeklyAttendanceResponseEncoder : GameCmdMessageEncoder<WeeklyAttendanceResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(WeeklyAttendanceResponse message)
    { var bytes=new byte[4];BinaryPrimitives.WriteUInt32LittleEndian(bytes,message.Result);return OnePayload(message.Type,bytes); }
}
public sealed record AttendanceCompleted(SelectedSessionIdentity Session,bool Succeeded) : INotification<AttendanceCompleted>;
public sealed class AttendanceCompletedHandler(ISelectedSessionDomainService sessions) : INotificationHandler<AttendanceCompleted>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,AttendanceCompleted notice,CancellationToken ct)
        => ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(recipient.CharacterId==notice.Session.CharacterId
            && sessions.IsInWorld(notice.Session) ? [new WeeklyAttendanceResponse(notice.Succeeded ? 0u : 1u)] : []);
}
public sealed class WeeklyAttendanceHandler(ICommandBus commands) : ClientMessageHandler<WeeklyAttendanceRequest>, IProtocolCommandMessageHandler<GameWeeklyAttendanceCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, WeeklyAttendanceRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameWeeklyAttendanceCommand(context, message), ct).ConfigureAwait(false);
}
