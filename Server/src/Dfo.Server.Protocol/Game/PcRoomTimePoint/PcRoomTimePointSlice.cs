using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.PcRoomTimePoint;

public sealed record PcRoomTimePointMessage(GameMessageMetadata Metadata, PcRoomTimePointRequest Request) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GamePcRoomTimePoint;
}

internal sealed class PcRoomTimePointDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 2) return null;
        PcRoomTimePointRequest request = (body[0], body[1]) switch
        {
            (0, 0xFF) => new(PcRoomTimePointAction.Query, 0),
            (1, 0xFF) => new(PcRoomTimePointAction.Daily, 0),
            (2, 0xFF) => new(PcRoomTimePointAction.Daily, 1),
            (4, 0xFF) => new(PcRoomTimePointAction.Daily, 2),
            (8, 0xFF) => new(PcRoomTimePointAction.Daily, 3),
            (0x10, <= 3) => new(PcRoomTimePointAction.Period, body[1]),
            _ => new(PcRoomTimePointAction.Unknown, -1),
        };
        return new PcRoomTimePointMessage(metadata, request);
    }
}

internal sealed record PcRoomTimePointStateMessage(PcRoomTimePointState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0232;

    internal override byte[] EncodeBody()
    {
        var body = new byte[17];
        BinaryPrimitives.WriteUInt32LittleEndian(body, State.DailySeconds);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), State.CompletedDays);
        body[8] = State.DailyClaimed;
        // Offset +9 is still unidentified; ServerS4A21 sends zero in this position.
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(13), State.PeriodGrayMask);
        return body;
    }
}

public sealed record PcRoomTimePointCommand(NetworkDispatchContext Dispatch, PcRoomTimePointMessage Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class PcRoomTimePointCommandHandler(ISelectedSessionDomainService sessions, IPcRoomTimePointDomainService activity,
    ICommandWorkUnits units, ICommandProjections projections, TimeProvider clock) : ICommandHandler<PcRoomTimePointCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, PcRoomTimePointCommand command, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(command.Dispatch.Connection.ConnectionId, out var session)) return false;
        var result = await units.WriteAsync(execution, new("PcRoomTimePoint", [new(session, command.Dispatch.Connection, command.Input.Metadata)]),
            (_, token) => activity.ProcessAsync(session, clock.GetUtcNow(), command.Input.Request, token), ct);
        if (result.State is not { } state) return false;

        // A21 has no same-opcode CMD response participant for this request.
        await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), new PcRoomTimePointUpdated(session, state), ct);
        return command.Input.Request.Action == PcRoomTimePointAction.Query || result.Claimed;
    }
}

internal sealed class PcRoomTimePointHandler(ICommandBus commands)
    : ClientMessageHandler<PcRoomTimePointMessage>, IProtocolCommandMessageHandler<PcRoomTimePointCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PcRoomTimePointMessage message, CancellationToken ct) =>
        _ = await commands.SendAsync(new PcRoomTimePointCommand(context, message), ct);
}

internal sealed class PcRoomTimePointUpdatedHandler(ISelectedSessionDomainService sessions) : INotificationHandler<PcRoomTimePointUpdated>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        PcRoomTimePointUpdated notice, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(recipient.CharacterId == notice.Session.CharacterId
            && sessions.IsInWorld(notice.Session) ? [new PcRoomTimePointStateMessage(notice.State)] : []);
}

internal sealed class PcRoomTimePointClientParticipant(IPcRoomTimePointDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal }) return [];
        var state = await activity.StateAsync(context.Session.AccountId, context.At, ct);
        if (state is null) return [];
        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return [new(anchor, [new PcRoomTimePointStateMessage(state)])];
    }
}

internal static class PcRoomTimePointProtocolRegistration
{
    internal static void AddPcRoomTimePointSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<PcRoomTimePointClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 503), new(ManagedEventClientAnchor.RefreshAfterInformation, 503));
        services.RegisterProtocolMessageHandler<PcRoomTimePointHandler, PcRoomTimePointMessage, PcRoomTimePointCommand>(
            ClientMessageType.GamePcRoomTimePoint);
        services.AddProtocolCommandHandler<PcRoomTimePointCommand, bool, PcRoomTimePointCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GamePcRoomTimePoint, typeof(PcRoomTimePointMessage)));
        services.AddGameCmdMessageDecoder<PcRoomTimePointDecoder>(ClientMessageType.GamePcRoomTimePoint);
        services.AddGameNotiMessageEncoder<PcRoomTimePointStateMessage, GameNotiStateSynchronizationEncoder<PcRoomTimePointStateMessage>>();
        services.AddNotificationHandler<PcRoomTimePointUpdated, PcRoomTimePointUpdatedHandler>();
    }
}
