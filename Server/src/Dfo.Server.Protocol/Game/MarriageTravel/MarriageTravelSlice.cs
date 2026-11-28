using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MarriageTravel;

internal sealed record SpouseLocationRequest(GameMessageMetadata Metadata, uint PartnerId, BusinessSlot? Ticket)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCheckMoveToPartner;
}

internal sealed record SpouseTravelRequest(GameMessageMetadata Metadata, BusinessSlot? Ticket, int Town, int Area, int X, int Y)
    : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameMoveToPartner;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory | ReplayProjectionNeeds.TownLocation;
}

internal static class MarriageTravelSlots
{
    internal static BusinessSlot? Decode(ReadOnlySpan<byte> field)
    {
        var slot = BinaryPrimitives.ReadInt32LittleEndian(field);
        try { return A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, slot)); }
        catch (InventorySlotMappingException) { return null; }
    }
}

internal sealed class SpouseLocationDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 22) throw new InvalidDataException("CHECK_MOVE_TO_PARTNER requires a 22-byte A21 body.");
        return new SpouseLocationRequest(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body[14..]),
            MarriageTravelSlots.Decode(body[18..]));
    }
}

internal sealed class SpouseTravelDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 34) throw new InvalidDataException("MOVE_TO_PARTNER requires a 34-byte A21 body.");
        return new SpouseTravelRequest(metadata, MarriageTravelSlots.Decode(body[14..]),
            BinaryPrimitives.ReadInt32LittleEndian(body[18..]), BinaryPrimitives.ReadInt32LittleEndian(body[22..]),
            BinaryPrimitives.ReadInt32LittleEndian(body[26..]), BinaryPrimitives.ReadInt32LittleEndian(body[30..]));
    }
}

internal sealed record SpouseLocationReply(SpouseLocation? Location) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCheckMoveToPartner;
}

internal sealed class SpouseLocationEncoder : GameCmdMessageEncoder<SpouseLocationReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SpouseLocationReply message)
    {
        // Dispatcher result flag, then the 22 bytes copied by RVA00893880.
        var body = new byte[23];
        body[0] = 1;
        if (message.Location is { } location)
        {
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(5), checked((short)location.ChannelId));
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(11), location.Position.TownId);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(15), location.Position.AreaId);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(19), location.Position.X);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(21), location.Position.Y);
        }
        // The native client shows its unavailable dialog for channel or town zero.
        return OnePayload(message, body);
    }
}
