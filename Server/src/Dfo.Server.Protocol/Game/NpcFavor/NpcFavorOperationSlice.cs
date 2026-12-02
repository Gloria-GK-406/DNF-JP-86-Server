using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.NpcFavor;

internal sealed record NpcFavorOperationRequest(GameMessageMetadata Metadata, int NpcId = 0, GameSlot? Slot = null,
    IReadOnlyList<NpcDyeColor>? Colors = null)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameNpcFavorOperation;
}

internal sealed class NpcFavorOperationDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length < 6) return new NpcFavorOperationRequest(metadata);
        var npc = BinaryPrimitives.ReadInt32LittleEndian(body[1..]);
        if (npc <= 0) return new NpcFavorOperationRequest(metadata);

        // Space 0x24 identifies the six crystals. The native writer supplies Main/354..359.
        if (body[0] == 0 && body.Length == 8 && body[5] == 0x24)
        {
            var slot = BinaryPrimitives.ReadUInt16LittleEndian(body[6..]);
            if (slot is >= 354 and <= 359)
                return new NpcFavorOperationRequest(metadata, npc, new(InventoryContainerType.Main, slot));
        }

        var count = body[5];
        if (body[0] != 1 || count is < 1 or > NpcDyeColor.PartCount || body.Length != 6 + 2 * count)
            return new NpcFavorOperationRequest(metadata);

        var colors = new NpcDyeColor[count];
        for (var i = 0; i < count; i++)
            colors[i] = new(body[6 + i * 2], body[7 + i * 2]);
        return new NpcFavorOperationRequest(metadata, npc, Colors: colors);
    }
}

internal sealed record NpcFavorGiftReply(int NpcId, int Points, ushort Increase, byte GiftsUsed, byte? Error = null)
    : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameNpcFavorOperation;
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

internal sealed record NpcFavorDyeReply(int NpcId, IReadOnlyList<NpcDyeColor> Colors) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameNpcFavorOperation;
}

internal sealed class NpcFavorDyeEncoder : GameCmdMessageEncoder<NpcFavorDyeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(NpcFavorDyeReply message)
    {
        Span<byte> payload = stackalloc byte[6 + 2 * message.Colors.Count];
        payload[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(payload[1..], message.NpcId);
        NpcFavorDyePayload.WriteColors(payload[5..], message.Colors);
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

internal static class NpcFavorDyePayload
{
    public static void WriteColors(Span<byte> destination, IReadOnlyList<NpcDyeColor> colors)
    {
        destination[0] = checked((byte)colors.Count);
        for (var i = 0; i < colors.Count; i++)
        {
            destination[1 + i * 2] = colors[i].Part;
            destination[2 + i * 2] = colors[i].Palette;
        }
    }
}

internal sealed record GameNpcFavorOperationCommand(NetworkDispatchContext Dispatch, NpcFavorOperationRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameNpcFavorOperationCommandHandler(ISelectedSessionDomainService sessions,
    INpcFavorDomainService favor, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameNpcFavorOperationCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameNpcFavorOperationCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || input is { Slot: null, Colors: null }
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        if (input.Colors is { } colors)
        {
            var saved = await units.WriteAsync(context, new("npc-favor-dye", [new(actor, connection, input.Metadata)]),
                (_, token) => favor.DyeAsync(actor, input.NpcId, colors, token), ct).ConfigureAwait(false);
            if (saved)
                await outbox.RegisterCmdAsync(connection.ConnectionId, new NpcFavorDyeReply(input.NpcId, colors), ct)
                    .ConfigureAwait(false);
            return saved;
        }

        if (input.Slot is not { } source) return false;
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

internal sealed class NpcFavorOperationHandler(ICommandBus commands)
    : ClientMessageHandler<NpcFavorOperationRequest>, IProtocolCommandMessageHandler<GameNpcFavorOperationCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, NpcFavorOperationRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameNpcFavorOperationCommand(context, message), ct).ConfigureAwait(false);
}

internal static class NpcFavorOperationRegistration
{
    internal static void AddNpcFavorOperationSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<NpcFavorEntryParticipant>();
        const ClientMessageType type = ClientMessageType.GameNpcFavorOperation;
        services.AddGameCmdMessageDecoder<NpcFavorOperationDecoder>(type);
        services.AddGameCmdMessageEncoder<NpcFavorGiftReply, NpcFavorGiftEncoder>();
        services.AddGameCmdMessageEncoder<NpcFavorDyeReply, NpcFavorDyeEncoder>();
        services.AddProtocolCommandHandler<GameNpcFavorOperationCommand, bool, GameNpcFavorOperationCommandHandler>(
            new ProtocolCommandMessageBinding(type, typeof(NpcFavorOperationRequest)));
        services.RegisterProtocolMessageHandler<NpcFavorOperationHandler, NpcFavorOperationRequest, GameNpcFavorOperationCommand>(type);
    }
}
