using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.EmblemOperations;

internal sealed record EmblemOperationRequest(GameMessageMetadata Metadata, IReadOnlyList<EmblemMaterial>? Materials,
    EmblemCollectionInput? Collection) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => (ClientMessageType)((Metadata.Selector << 16) | Metadata.Type);
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class EmblemOperationDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        try
        {
            var type = (ClientMessageType)((metadata.Selector << 16) | metadata.Type);
            if (type == ClientMessageType.GameCompoundEmblem && body.Length > 0
                && body[0] is >= 2 and <= 5 && body.Length == 1 + body[0] * 6)
            {
                var materials = new EmblemMaterial[body[0]];
                for (var i = 0; i < materials.Length; i++)
                {
                    var row = body[(1 + i * 6)..];
                    var itemId = BinaryPrimitives.ReadInt32LittleEndian(row);
                    var slot = MainSlot(BinaryPrimitives.ReadUInt16LittleEndian(row[4..]));
                    if (itemId <= 0 || slot.Space != BusinessInventorySpace.AvatarEmblem) return new EmblemOperationRequest(metadata, null, null);
                    materials[i] = new(slot, itemId);
                }
                return new EmblemOperationRequest(metadata, materials, null);
            }

            // A21 RVA 012F61EA–012F6270 initializes only the final twelve bytes.
            if (type == ClientMessageType.GameCollectEmblem && body.Length == 26)
            {
                var box = MainSlot(BinaryPrimitives.ReadUInt16LittleEndian(body[14..]));
                var boxId = BinaryPrimitives.ReadInt32LittleEndian(body[16..]);
                var target = MainSlot(BinaryPrimitives.ReadUInt16LittleEndian(body[20..]));
                var targetId = BinaryPrimitives.ReadInt32LittleEndian(body[22..]);
                if (boxId > 0 && targetId > 0 && target.Space == BusinessInventorySpace.CarriedEquipment
                    && box.Space is BusinessInventorySpace.Material or BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
                    return new EmblemOperationRequest(metadata, null, new(new(box, boxId), target, targetId));
            }
        }
        catch (InventorySlotMappingException)
        {
            return new EmblemOperationRequest(metadata, null, null);
        }
        return new EmblemOperationRequest(metadata, null, null);
    }

    private static BusinessSlot MainSlot(ushort slot) =>
        A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, slot));
}

internal sealed record EmblemOperationReply(ServerMessageType MessageType, int ItemId = 0,
    int Count = 0, uint Status = 0, byte Reason = 0x16) : IGameCmdMessage;

internal sealed class EmblemOperationEncoder : GameCmdMessageEncoder<EmblemOperationReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EmblemOperationReply message)
    {
        if (message.MessageType == ServerMessageType.GameCompoundEmblem)
        {
            if (message.ItemId <= 0) return OnePayload(message, GameCmdEnvelope.Refuse(message.Reason));
            Span<byte> compound = stackalloc byte[9];
            compound[0] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(compound[1..], message.ItemId);
            BinaryPrimitives.WriteInt32LittleEndian(compound[5..], message.Count);
            return OnePayload(message, GameCmdEnvelope.Accept(compound));
        }

        // A21 RVA 00E5AA35 reads the status and item together after the CMD envelope.
        Span<byte> collection = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(collection, message.Status);
        BinaryPrimitives.WriteInt32LittleEndian(collection[4..], message.ItemId);
        return OnePayload(message, GameCmdEnvelope.Accept(collection));
    }
}
