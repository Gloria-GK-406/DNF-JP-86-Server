using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EquipmentSynthesizer;

public sealed record EquipmentSynthesizerRequest(GameMessageMetadata Metadata, ushort SynthesizerSlot,
    ushort FirstSlot, ushort SecondSlot, byte Mode, bool Valid) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameEquipmentSynthesizer;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class EquipmentSynthesizerDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 7
            ? new EquipmentSynthesizerRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body),
                BinaryPrimitives.ReadUInt16LittleEndian(body[2..]), BinaryPrimitives.ReadUInt16LittleEndian(body[4..]),
                body[6], true)
            : new EquipmentSynthesizerRequest(metadata, 0, 0, 0, 0, false);
}

public sealed record EquipmentSynthesizerResponse(byte Error, EquipmentSynthesizerRequest? Request = null,
    EquipmentSynthesizerReceipt? Receipt = null) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEquipmentSynthesizer;
}

internal sealed class EquipmentSynthesizerEncoder : GameCmdMessageEncoder<EquipmentSynthesizerResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EquipmentSynthesizerResponse message)
    {
        if (message.Receipt is not { } receipt) return OnePayload(message, new byte[] { 0, message.Error });
        var request = message.Request ?? throw new InvalidOperationException("Synthesizer success requires the original slots.");
        var item = receipt.Item;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)1);
        WriteConsumption(writer, request.FirstSlot);
        WriteConsumption(writer, request.SecondSlot);
        WriteConsumption(writer, request.SynthesizerSlot);
        writer.Write(checked((ushort)A21InventoryLayout.ToGameSlot(receipt.Result).Index));
        writer.Write(item.ItemId);
        writer.Write(item.InstanceValue);
        writer.Write(item.Attribute);
        writer.Write(item.Durability);
        writer.Write(item.SealFlag);
        writer.Write(item.EnchantCardId);
        writer.Write((byte)0);
        writer.Write(item.AmplifyType);
        writer.Write(item.AmplifyValue);
        writer.Write(0);
        writer.Write((byte)0); // extra u32 array count, RVA 0x01237A80
        writer.Write((ushort)0); // nested u16 read, RVA 0x00E612F0
        writer.Write((byte)0); // nested list count, RVA 0x00C88BC0
        writer.Write(new byte[10]); // nine unconditional scalar reads, including one u16
        writer.Write(4); writer.Write(0); // first initialized destination, 4 bytes
        writer.Write(8); writer.Write(0L); // second initialized destination, 8 bytes
        writer.Write((byte)0);
        return OnePayload(message, stream.ToArray());
    }

    private static void WriteConsumption(BinaryWriter writer, ushort slot)
    {
        writer.Write((byte)0);
        writer.Write(slot);
        writer.Write(1);
    }
}

internal sealed class EquipmentSynthesizerHandler(ICommandBus commands)
    : ClientMessageHandler<EquipmentSynthesizerRequest>, IProtocolCommandMessageHandler<GameEquipmentSynthesizerCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, EquipmentSynthesizerRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameEquipmentSynthesizerCommand(context, message), ct).ConfigureAwait(false);
}

internal static class EquipmentSynthesizerRegistration
{
    internal static void AddEquipmentSynthesizerSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameEquipmentSynthesizer;
        services.AddGameCmdMessageDecoder<EquipmentSynthesizerDecoder>(type);
        services.AddGameCmdMessageEncoder<EquipmentSynthesizerResponse, EquipmentSynthesizerEncoder>();
        services.AddProtocolCommandHandler<GameEquipmentSynthesizerCommand, bool, GameEquipmentSynthesizerCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(type, typeof(EquipmentSynthesizerRequest)));
        services.RegisterProtocolMessageHandler<EquipmentSynthesizerHandler, EquipmentSynthesizerRequest, GameEquipmentSynthesizerCommand>(type);
    }
}
