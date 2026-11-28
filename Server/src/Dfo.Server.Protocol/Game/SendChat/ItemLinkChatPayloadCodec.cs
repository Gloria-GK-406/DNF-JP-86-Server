using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Chat;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SendChat;

internal sealed class ItemLinkChatDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        try
        {
            var chat = SendChatDecoder.DecodeChat(metadata, body, out var offset);
            if (ItemLinkChatPayload.TryReadKeys(body[offset..], out var links))
                return new ItemLinkChatRequest(metadata, chat, links);
        }
        catch (InvalidDataException)
        {
            // Keep the existing chat refusal for a malformed link request.
        }
        return new ItemLinkChatRequest(metadata, null, []);
    }
}

internal static class ItemLinkChatPayload
{
    // Native chat input stops adding links at three. Its preview records are 0x8C bytes.
    private const int MaximumLinks = 3;
    private const int RecordLength = 140;
    private const int ItemIdOffset = 4;
    private const int SeedOffset = 8;
    private const byte LinkMarker = 0x7F;
    public const int MaximumTrailerLength = 1 + MaximumLinks * RecordLength;

    public static bool TryReadKeys(ReadOnlySpan<byte> trailer, out IReadOnlyList<ChatItemLinkKey> links)
    {
        links = [];
        if (trailer.IsEmpty || trailer[0] is 0 or > MaximumLinks
            || trailer.Length != 1 + trailer[0] * RecordLength) return false;

        var keys = new ChatItemLinkKey[trailer[0]];
        for (var i = 0; i < keys.Length; i++)
        {
            var record = trailer.Slice(1 + i * RecordLength, RecordLength);
            var itemId = BinaryPrimitives.ReadInt32LittleEndian(record[ItemIdOffset..]);
            if (itemId <= 0) return false;
            keys[i] = new(itemId, BinaryPrimitives.ReadInt32LittleEndian(record[SeedOffset..]));
        }
        links = keys;
        return true;
    }

    public static byte[]? ProjectText(ReadOnlySpan<byte> text, IReadOnlyList<ChatItemDisplay> items, int limit)
    {
        // Native text starts with DEL and has one DEL-delimited label per preview record.
        if (text.IsEmpty || text[0] != LinkMarker || text.IndexOfAnyInRange((byte)0, (byte)0x1F) >= 0) return null;
        using var output = new MemoryStream(limit);
        output.WriteByte(LinkMarker);
        text = text[1..];
        foreach (var item in items)
        {
            var start = text.IndexOf(LinkMarker);
            if (start < 0) return null;
            output.Write(text[..start]);
            text = text[(start + 1)..];
            var end = text.IndexOf(LinkMarker);
            if (end <= 0 || item.Name.AsSpan().IndexOfAnyInRange('\0', '\u001F') >= 0
                || item.Name.Contains((char)LinkMarker)) return null;
            if (output.Length + Encoding.UTF8.GetByteCount(item.Name) + 4 > limit) return null;
            output.WriteByte(LinkMarker);
            output.WriteByte((byte)'[');
            output.Write(Encoding.UTF8.GetBytes(item.Name));
            output.WriteByte((byte)']');
            output.WriteByte(LinkMarker);
            text = text[(end + 1)..];
        }
        if (text.Contains(LinkMarker) || output.Length + text.Length > limit) return null;
        output.Write(text);
        return output.ToArray();
    }

    public static byte[] Append(byte[] chat, IReadOnlyList<ChatItemDisplay> items)
    {
        if (items.Count is < 1 or > MaximumLinks)
            throw new InvalidDataException("Invalid chat item link count.");
        var body = new byte[chat.Length + 1 + items.Count * RecordLength];
        chat.CopyTo(body, 0);
        body[chat.Length] = (byte)items.Count;
        for (var i = 0; i < items.Count; i++)
        {
            var record = body.AsSpan(chat.Length + 1 + i * RecordLength, RecordLength);
            var item = items[i];
            // VA 013278F4/01324067 derive the item's color and construct the tooltip from public fields.
            BinaryPrimitives.WriteInt32LittleEndian(record[ItemIdOffset..], item.Key.ItemId);
            BinaryPrimitives.WriteInt32LittleEndian(record[SeedOffset..], item.Key.AttributeSeed);
            record[0x0C] = item.Attribute;
            record[0x0D] = item.EnchantUpgradeCount;
            BinaryPrimitives.WriteUInt16LittleEndian(record[0x0E..], item.Durability);
            record[0x10] = item.Sealed ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteInt32LittleEndian(record[0x14..], item.EnchantCardId);
            record[0x18] = item.AmplifyType;
            BinaryPrimitives.WriteUInt16LittleEndian(record[0x1A..], item.AmplifyValue);
        }
        return body;
    }
}

internal sealed class ItemLinkChatLineEncoder : GameNotiMessageEncoder<ItemLinkChatLine>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ItemLinkChatLine message) =>
        OnePayload(message, ItemLinkChatPayload.Append(ChatLineEncoder.EncodeBody(message.Line), message.Items));
}

internal sealed class NamedItemLinkChatLineEncoder : GameNotiMessageEncoder<NamedItemLinkChatLine>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(NamedItemLinkChatLine message) =>
        OnePayload(message, ItemLinkChatPayload.Append(WhisperEncoder.EncodeBody(message.Line, GameProtocol.ServerIndex), message.Items));
}

internal sealed class ItemLinkMegaphoneEncoder : GameNotiMessageEncoder<ItemLinkMegaphone>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ItemLinkMegaphone message) =>
        OnePayload(message, ItemLinkChatPayload.Append(MegaphoneEncoder.EncodeBody(message.Line), message.Items));
}
