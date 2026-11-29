using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.NpcFavor;

internal sealed record NpcFavorGiftRequest(GameMessageMetadata Metadata, int NpcId = 0, GameSlot? Slot = null)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameNpcFavorGift;
}

internal sealed class NpcFavorGiftDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        // Space 0x24 identifies the six crystals. The native writer supplies Main/354..359.
        if (body.Length != 8 || body[0] != 0 || body[5] != 0x24)
            return new NpcFavorGiftRequest(metadata);
        var npc = BinaryPrimitives.ReadInt32LittleEndian(body[1..]);
        var slot = BinaryPrimitives.ReadUInt16LittleEndian(body[6..]);
        return npc > 0 && slot is >= 354 and <= 359
            ? new NpcFavorGiftRequest(metadata, npc, new(InventoryContainerType.Main, slot))
            : new NpcFavorGiftRequest(metadata);
    }
}

internal sealed record NpcFavorGiftReply(int NpcId, int Points, ushort Increase, byte GiftsUsed, byte? Error = null)
    : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameNpcFavorGift;
}

internal sealed class NpcFavorGiftEncoder : GameCmdMessageEncoder<NpcFavorGiftReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(NpcFavorGiftReply message)
    {
        if (message.Error is { } error) return OnePayload(message, GameCmdEnvelope.Refuse(error));
        Span<byte> payload = stackalloc byte[12];
        payload[0] = 0;
        BinaryPrimitives.WriteInt32LittleEndian(payload[1..], message.NpcId);
        BinaryPrimitives.WriteUInt16LittleEndian(payload[5..], message.Increase);
        BinaryPrimitives.WriteInt32LittleEndian(payload[7..], message.Points);
        payload[11] = message.GiftsUsed;
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

internal sealed record GameNpcFavorGiftCommand(NetworkDispatchContext Dispatch, NpcFavorGiftRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameNpcFavorGiftCommandHandler(ISelectedSessionDomainService sessions,
    INpcFavorDomainService favor, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameNpcFavorGiftCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameNpcFavorGiftCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (input.Slot is not { } source || GameRequestFreshness.IsStale(input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        var slot = A21InventoryLayout.ToBusinessSlot(source);
        var result = await units.WriteAsync(context, new("npc-favor-gift", [new(actor, connection, input.Metadata)]),
            (_, token) => favor.GiveAsync(actor, input.NpcId, slot, token), ct).ConfigureAwait(false);
        if (result.Refusal == NpcGiftRefusal.DailyLimit)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new NpcFavorGiftReply(input.NpcId, 0, 0, 0, 0x66), ct)
                .ConfigureAwait(false);
            return false;
        }
        if (result.Refusal != NpcGiftRefusal.None) return false;

        var at = clock.GetUtcNow();
        var inventory = result.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new(source.Space, [new(null, source.Index, remaining)], at))
            : GameInventoryDelivery.ClearedSlotNotification(source.Space, source.Index, at);
        await outbox.RegisterBatchAsync(connection,
            [new NpcFavorGiftReply(input.NpcId, result.Points, result.Increase, result.GiftsUsed), inventory], ct)
            .ConfigureAwait(false);
        return true;
    }
}

internal sealed class NpcFavorGiftHandler(ICommandBus commands)
    : ClientMessageHandler<NpcFavorGiftRequest>, IProtocolCommandMessageHandler<GameNpcFavorGiftCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, NpcFavorGiftRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameNpcFavorGiftCommand(context, message), ct).ConfigureAwait(false);
}

internal static class NpcFavorGiftRegistration
{
    internal static void AddNpcFavorGiftSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameNpcFavorGift;
        services.AddGameCmdMessageDecoder<NpcFavorGiftDecoder>(type);
        services.AddGameCmdMessageEncoder<NpcFavorGiftReply, NpcFavorGiftEncoder>();
        services.AddProtocolCommandHandler<GameNpcFavorGiftCommand, bool, GameNpcFavorGiftCommandHandler>(
            new ProtocolCommandMessageBinding(type, typeof(NpcFavorGiftRequest)));
        services.RegisterProtocolMessageHandler<NpcFavorGiftHandler, NpcFavorGiftRequest, GameNpcFavorGiftCommand>(type);
    }
}
