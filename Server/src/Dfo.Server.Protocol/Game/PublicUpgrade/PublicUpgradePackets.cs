using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.PublicUpgrade;

internal sealed record PublicUpgradeRequest(GameMessageMetadata Metadata, bool Valid, ushort First = 0,
    ushort Second = 0, int ItemId = 0, int Gold = 0, int Cubes = 0, byte[]? Title = null) : IClientNetworkMessage
{
    public ClientMessageType MessageType => (ClientMessageType)(0x10000 | Metadata.Type);
}

internal sealed class PublicUpgradeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        switch ((ClientMessageType)(0x10000 | metadata.Type))
        {
            case ClientMessageType.GamePublicUpgradeOpen or ClientMessageType.GamePublicUpgradeJoin when body.Length == 4:
                return new PublicUpgradeRequest(metadata, true, ReadU16(body), ReadU16(body[2..]));
            case ClientMessageType.GamePublicUpgradeSelect when body.Length == 6:
                return new PublicUpgradeRequest(metadata, true, ReadU16(body[4..]), ItemId: ReadInt(body));
            case ClientMessageType.GamePublicUpgradeDonate:
                return Donation(metadata, body);
            case ClientMessageType.GamePublicUpgradeTitle when body.Length is >= 4 and <= 84 && ReadInt(body) == body.Length - 4:
                return new PublicUpgradeRequest(metadata, true, Title: body[4..].ToArray());
            case ClientMessageType.GamePublicUpgradeClose or ClientMessageType.GamePublicUpgradeLeave
                or ClientMessageType.GamePublicUpgradeStart or ClientMessageType.GamePublicUpgradeCancel:
                return new PublicUpgradeRequest(metadata, body.IsEmpty);
            default:
                return new PublicUpgradeRequest(metadata, false);
        }
    }

    private static PublicUpgradeRequest Donation(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty || body[0] is < 1 or > 2 || body.Length != 1 + body[0] * 8)
            return new(metadata, false);
        int gold = 0, cubes = 0;
        for (var offset = 1; offset < body.Length; offset += 8)
        {
            var id = ReadInt(body[offset..]);
            var value = ReadInt(body[(offset + 4)..]);
            if (value <= 0) return new(metadata, false);
            if (id == 0 && gold == 0) gold = value;
            else if (id == PublicUpgradePackets.ClearCube && cubes == 0) cubes = value;
            else return new(metadata, false);
        }
        return new(metadata, true, Gold: gold, Cubes: cubes);
    }

    private static ushort ReadU16(ReadOnlySpan<byte> body) => BinaryPrimitives.ReadUInt16LittleEndian(body);
    private static int ReadInt(ReadOnlySpan<byte> body) => BinaryPrimitives.ReadInt32LittleEndian(body);
}

internal sealed record PublicUpgradeReply(ServerMessageType MessageType, byte Error) : IGameCmdMessage;

internal sealed class PublicUpgradeReplyEncoder : GameCmdMessageEncoder<PublicUpgradeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PublicUpgradeReply message) =>
        OnePayload(message, message.Error == 0 ? new byte[] { 1 } : new byte[] { 0, message.Error });
}

internal sealed record PublicUpgradeNotice(ServerMessageType MessageType, byte[] Body) : IGameNotiMessage;

internal sealed class PublicUpgradeNoticeEncoder : GameNotiMessageEncoder<PublicUpgradeNotice>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PublicUpgradeNotice message) =>
        OnePayload(message, message.Body);
}

internal static class PublicUpgradePackets
{
    internal const int ClearCube = 3037;

    internal static PublicUpgradeNotice Created(PublicUpgradeRoom room) =>
        Write(ServerMessageType.GamePublicUpgradeCreated, writer => WriteAddress(writer, room));

    internal static PublicUpgradeNotice Closed(PublicUpgradeRoom room) =>
        Write(ServerMessageType.GamePublicUpgradeClosed, writer =>
        {
            writer.Write(room.Id);
            writer.Write(room.Host.Session.WireUserId);
        });

    internal static PublicUpgradeNotice Rooms(IReadOnlyList<PublicUpgradeRoom> rooms) =>
        Write(ServerMessageType.GamePublicUpgradeList, writer =>
        {
            writer.Write((ushort)rooms.Count);
            foreach (var room in rooms)
            {
                WriteAddress(writer, room);
                writer.Write(room.WaitingUntil is not null ? (byte)1 : room.LastResult is not null ? (byte)2 : (byte)0);
                writer.Write(room.Selection?.Item.ItemId ?? -1);
                writer.Write(room.Selection?.Item.ReinforcementLevel ?? (byte)0);
            }
        });

    internal static PublicUpgradeNotice Details(PublicUpgradeRoom room) =>
        Write(ServerMessageType.GamePublicUpgradeDetails, writer =>
        {
            writer.Write(room.Id);
            writer.Write((byte)0);
            writer.Write(room.Host.Session.WireUserId);
            WriteText(writer, room.Title.AsSpan());
            writer.Write((ushort)room.Spectators.Length);
            foreach (var viewer in room.Spectators) writer.Write(viewer.Session.WireUserId);
        });

    internal static PublicUpgradeNotice Selected(PublicUpgradeRoom room, PublicUpgradeSelection selection) =>
        Write(ServerMessageType.GamePublicUpgradeSelected, writer =>
        {
            writer.Write(room.Id);
            writer.Write(SelectionWireSlot(selection));
            writer.Write(selection.Item.ItemId);
            writer.Write(selection.Item.ReinforcementLevel);
        });

    internal static IGameNotiMessage Preview(PublicUpgradeSelection selection, DateTimeOffset at) =>
        new InventoryDeltaMessage((InventoryContainerType)30,
            [new(selection.Item.ItemUid, SelectionWireSlot(selection), selection.Item.ToCore())], at);

    private static short SelectionWireSlot(PublicUpgradeSelection selection) =>
        checked((short)A21InventoryLayout.ToGameSlot(selection.Slot).Index);

    internal static PublicUpgradeNotice Completed(PublicUpgradeRoom room, PublicUpgradeResult result) =>
        Write(ServerMessageType.GamePublicUpgradeResult, writer =>
        {
            writer.Write(room.Id);
            writer.Write(result.Outcome switch
            {
                EquipmentReinforcementOutcome.Succeeded => (byte)0,
                EquipmentReinforcementOutcome.Destroyed => (byte)2,
                _ => (byte)1,
            });
            writer.Write(result.ItemId);
            writer.Write(result.Level);
        });

    internal static PublicUpgradeNotice Totals(PublicUpgradeRoom room) =>
        Write(ServerMessageType.GamePublicUpgradeTotals, writer =>
        {
            writer.Write(room.Id);
            writer.Write((byte)2);
            writer.Write(0);
            writer.Write(room.Gold);
            writer.Write(ClearCube);
            writer.Write(room.Cubes);
        });

    internal static PublicUpgradeNotice Gift(ushort room, byte[] name, int itemId, int count) =>
        Write(ServerMessageType.GamePublicUpgradeGift, writer =>
        {
            writer.Write(room);
            WriteText(writer, name);
            writer.Write(itemId);
            writer.Write(count);
        });

    internal static PublicUpgradeNotice Member(ServerMessageType type, ushort uid) => Write(type, writer => writer.Write(uid));
    internal static PublicUpgradeNotice Title(PublicUpgradeRoom room) =>
        Write(ServerMessageType.GamePublicUpgradeTitleChanged, writer => WriteText(writer, room.Title.AsSpan()));

    private static void WriteAddress(BinaryWriter writer, PublicUpgradeRoom room)
    {
        writer.Write(room.Id);
        writer.Write(room.Host.Session.WireUserId);
        writer.Write(room.Host.Area.TownId);
        writer.Write(room.Host.Area.AreaId);
        writer.Write(room.X);
        writer.Write(room.Y);
    }

    private static void WriteText(BinaryWriter writer, ReadOnlySpan<byte> bytes)
    {
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    private static PublicUpgradeNotice Write(ServerMessageType type, Action<BinaryWriter> compose)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        compose(writer);
        return new(type, stream.ToArray());
    }
}
