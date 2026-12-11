using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.SlotMachine;

internal sealed record SlotMachineRequest(GameMessageMetadata Metadata, ClientMessageType MessageType) : IClientNetworkMessage;

internal sealed class SlotMachineDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var type = (ClientMessageType)((metadata.Selector << 16) | metadata.Type);
        return body.IsEmpty && type is ClientMessageType.GameSlotMachineStart or ClientMessageType.GameSlotMachineExecute
            ? new SlotMachineRequest(metadata, type) : null;
    }
}

internal sealed record SlotMachineResponse(SlotMachineAction Action, SlotMachineResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => Action == SlotMachineAction.OpenWindow
        ? ServerMessageType.GameSlotMachineStart : ServerMessageType.GameSlotMachineExecute;
}

internal sealed class SlotMachineEncoder : GameCmdMessageEncoder<SlotMachineResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SlotMachineResponse message) =>
        OnePayload(message, Encode(message.Result));

    private static byte[] Encode(SlotMachineResult result)
    {
        if (result.Status == SlotMachineStatus.Ready) return [1];
        if (result is not { Status: SlotMachineStatus.Settled, View: { } view, Payout: { } payout }) return [0, 2];

        // The client queues these records for window 0x2F2. This activity delivers rewards by mail.
        var body = new byte[8];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), (ushort)view.Remaining);
        body[3] = 0;
        body[4] = 3;
        body[5] = payout.Reels.First;
        body[6] = payout.Reels.Second;
        body[7] = payout.Reels.Third;
        return body;
    }
}

internal sealed record SlotMachineStateMessage(SlotMachineView? View) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x03F6;

    internal override byte[] EncodeBody()
    {
        var body = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(body, (ushort)(View?.Remaining ?? 0));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), (ushort)(View?.Settled ?? 0));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), (ushort)(View?.RecommendedClears ?? 0));
        return body;
    }
}

internal sealed record SlotMachineCommand(NetworkDispatchContext Dispatch, SlotMachineRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class SlotMachineHandler(ICommandBus commands)
    : ClientMessageHandler<SlotMachineRequest>, IProtocolCommandMessageHandler<SlotMachineCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SlotMachineRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new SlotMachineCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class SlotMachineCommandHandler(ISelectedSessionDomainService sessions, ISlotMachineDomainService game,
    ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<SlotMachineCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, SlotMachineCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var session)) return false;

        var opening = command.Input.MessageType == ClientMessageType.GameSlotMachineStart;
        var action = opening ? SlotMachineAction.OpenWindow : SlotMachineAction.Execute;
        var work = new CommandWorkUnitDeclaration("SlotMachine", [new(session, connection, command.Input.Metadata)]);
        var result = opening
            ? await units.ReadOnlyAsync(execution, work, token => game.PlayAsync(session, action, token), ct).ConfigureAwait(false)
            : await units.WriteAsync(execution, work, (_, token) => game.PlayAsync(session, action, token), ct).ConfigureAwait(false);
        IReadOnlyList<IGameServerMessage> frames = result.View is { } view
            ? [new SlotMachineResponse(action, result), new SlotMachineStateMessage(view)]
            : [new SlotMachineResponse(action, result)];
        if (sessions.IsInWorld(session))
            await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Status is SlotMachineStatus.Ready or SlotMachineStatus.Settled;
    }
}

internal sealed class SlotMachineClientParticipant(ISlotMachineDomainService game) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.Refresh refresh
            && (refresh.Reason is not EventRefreshReason.ManagedEventChanged change || change.EventId != SlotMachineActivity.EventId))
            return [];

        var state = await game.ReadAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (state is null && context.Moment != ManagedEventClientMoment.Refresh) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => ManagedEventClientAnchor.RefreshAfterInformation,
        };
        return [new(anchor, [new SlotMachineStateMessage(state)])];
    }
}

internal static class SlotMachineRegistration
{
    internal static void AddSlotMachineSlice(this IServiceCollection services)
    {
        services.AddChatCommand<SlotMachineChat>();
        ClientMessageType[] types = [ClientMessageType.GameSlotMachineStart, ClientMessageType.GameSlotMachineExecute];
        services.AddProtocolCommandHandler<SlotMachineCommand, bool, SlotMachineCommandHandler>(
            [..types.Select(type => new ProtocolCommandMessageBinding(type, typeof(SlotMachineRequest)))]);
        services.AddGameCmdMessageDecoder<SlotMachineDecoder>(ClientMessageType.GameSlotMachineStart);
        services.AddGameCmdMessageDecoder<SlotMachineDecoder>(ClientMessageType.GameSlotMachineExecute);
        foreach (var type in types)
            services.RegisterProtocolMessageHandler<SlotMachineHandler, SlotMachineRequest, SlotMachineCommand>(type);
        services.AddGameCmdMessageEncoder<SlotMachineResponse, SlotMachineEncoder>();
        services.AddGameNotiMessageEncoder<SlotMachineStateMessage, GameNotiStateSynchronizationEncoder<SlotMachineStateMessage>>();
        services.AddManagedEventClientParticipant<SlotMachineClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 522), new(ManagedEventClientAnchor.RefreshAfterInformation, 522),
            new(ManagedEventClientAnchor.AfterTownReturn, 522));
    }
}
