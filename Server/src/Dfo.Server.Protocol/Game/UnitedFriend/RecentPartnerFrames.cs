using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

public sealed record RecentPartnerListRequest(GameMessageMetadata Metadata, bool IsEmpty) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameRecentPartnerList;
}

internal sealed record RecentPartnerEntry(byte[] Name, ushort Channel, byte Level, uint Job, byte Career, uint Dungeon, uint PlayedAt);

internal sealed record RecentPartnerListResponse(IReadOnlyList<RecentPartnerEntry>? Entries) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameRecentPartnerList;
}

internal sealed record RecentPartnerPresenceMessage(byte[] Name, ushort Channel) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameRecentPartnerPresence;
}

internal sealed class RecentPartnerListDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new RecentPartnerListRequest(metadata, body.IsEmpty);
}

internal sealed class RecentPartnerListEncoder : GameCmdMessageEncoder<RecentPartnerListResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(RecentPartnerListResponse message) =>
        OnePayload(message, EncodeBody(message));

    internal static byte[] EncodeBody(RecentPartnerListResponse message)
    {
        if (message.Entries is not { } entries) return GameCmdEnvelope.Refuse(0);
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write((uint)entries.Count);
        foreach (var entry in entries)
        {
            writer.Write(GameProtocol.ServerIndex);
            writer.Write(entry.Channel);
            writer.Write((uint)entry.Name.Length);
            writer.Write(entry.Name);
            writer.Write(entry.Level);
            writer.Write(entry.Job);
            writer.Write(entry.Career);
            writer.Write(entry.Dungeon);
            writer.Write(entry.PlayedAt);
        }
        return GameCmdEnvelope.Accept(body.ToArray());
    }
}

internal sealed class RecentPartnerPresenceEncoder : GameNotiMessageEncoder<RecentPartnerPresenceMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(RecentPartnerPresenceMessage message) =>
        OnePayload(message, EncodeBody(message));

    internal static byte[] EncodeBody(RecentPartnerPresenceMessage message)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write(1u);
        writer.Write(GameProtocol.ServerIndex);
        writer.Write((uint)message.Name.Length);
        writer.Write(message.Name);
        writer.Write(message.Channel);
        return body.ToArray();
    }
}
