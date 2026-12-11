using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Farm;

internal sealed record FarmRequest(GameMessageMetadata Metadata, FarmMove? Move) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameFarmEventAction;
}
internal sealed class FarmDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        FarmMove? move = null;
        try
        {
            if (body is [0]) move = new(FarmAction.Show);
            else if (body is [4]) move = new(FarmAction.Feed);
            else if (body.Length == 3 && body[0] is 1 or 2)
                move = new(body[0] == 1 ? FarmAction.Expand : FarmAction.Plant, MaterialSlot: Slot(body[1..]));
            else if (body.Length == 5 && body[0] == 3)
                move = new(FarmAction.Tend, BinaryPrimitives.ReadUInt16LittleEndian(body[1..]) + 1, MaterialSlot: Slot(body[3..]));
        }
        catch (InventorySlotMappingException) { }
        return new FarmRequest(metadata, move);
    }
    private static BusinessSlot Slot(ReadOnlySpan<byte> value) => A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, BinaryPrimitives.ReadUInt16LittleEndian(value)));
}
internal sealed record FarmState(FarmView View) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x028B;
    internal override byte[] EncodeBody()
    {
        var sheep = View.Plots.Select((point, key) => (point, key)).Where(row => row.point != 0).ToArray();
        var bytes = new byte[9 + 3 * sheep.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, checked((ushort)Math.Min(ushort.MaxValue, View.Score)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(2), checked((uint)(View.FeedSeconds - View.SecondsToFeed)));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), checked((ushort)View.Level));
        bytes[8] = checked((byte)sheep.Length);
        for (var i = 0; i < sheep.Length; i++)
        {
            var (point, key) = sheep[i];
            bytes[9 + i * 3] = checked((byte)key);
            bytes[10 + i * 3] = checked((byte)(1 + (point - 1) / 10));
            bytes[11 + i * 3] = checked((byte)((point - 1) % 10));
        }
        return bytes;
    }
}
internal static class FarmProjection
{
    internal static List<IGameServerMessage> Messages(FarmResult result, DateTimeOffset now)
    {
        var frames = new List<IGameServerMessage>();
        if (result.DebitSlot is { } debit)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit);
            frames.Add(result.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space, [new InventoryItemState(null, slot.Index, remaining)], now))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now));
        }
        if (result.View is { } view) frames.Add(new FarmState(view));
        return frames;
    }
}
internal sealed record GameFarmCommand(NetworkDispatchContext Dispatch, FarmRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
internal sealed class GameFarmCommandHandler(ISelectedSessionDomainService sessions, IFarmDomainService farm,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock, ILogger<GameFarmCommandHandler> logger) : ICommandHandler<GameFarmCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameFarmCommand command, CancellationToken ct)
    {
        var id = command.Dispatch.Connection.ConnectionId;
        if (GameRequestFreshness.IsStale(command.Input.Metadata) || command.Input.Move is not { } move
            || sessions.FindByConnection(id) is not { } session || !sessions.IsInWorld(session)) return false;
        var recipient = new SelectedSessionRecipient(session, command.Dispatch.Connection, command.Input.Metadata);
        var result = await units.WriteAsync(execution, new("Farm", [recipient]),
            (_, token) => farm.PlayAsync(session, move, token), ct);
        logger.LogDebug("Farm action {Action} for {Character}: {Status}, state={HasState}",
            move.Action, session.CharacterId, result.Status, result.View is not null);
        var frames = FarmProjection.Messages(result, clock.GetUtcNow());
        if (frames.Count > 0) await outbox.RegisterExplicitAsync(id, new(frames, []), ct);
        return result.View is not null;
    }
}
internal sealed class FarmHandler(ICommandBus commands) : ClientMessageHandler<FarmRequest>, IProtocolCommandMessageHandler<GameFarmCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, FarmRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameFarmCommand(context, message), ct);
}
internal static class FarmRegistration
{
    internal static void AddFarmSlice(this IServiceCollection services)
    {
        services.AddChatCommand<FarmChat>();
        services.AddGameCmdMessageDecoder<FarmDecoder>(ClientMessageType.GameFarmEventAction);
        services.AddGameNotiMessageEncoder<FarmState, GameNotiStateSynchronizationEncoder<FarmState>>();
        services.AddProtocolCommandHandler<GameFarmCommand, bool, GameFarmCommandHandler>(new ProtocolCommandMessageBinding(ClientMessageType.GameFarmEventAction, typeof(FarmRequest)));
        services.RegisterProtocolMessageHandler<FarmHandler, FarmRequest, GameFarmCommand>(ClientMessageType.GameFarmEventAction);
    }
}
