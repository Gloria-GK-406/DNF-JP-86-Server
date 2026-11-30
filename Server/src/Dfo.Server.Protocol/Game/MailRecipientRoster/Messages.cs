using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MailRecipientRoster;

public sealed record MailRecipientRosterRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameMailRecipientRoster;
    public byte ServerGroup => Metadata.Reserved;
}

public sealed record MailRecipientRosterNotice(byte ServerGroup, IReadOnlyList<byte[]> Names) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMailRecipientRoster;
}
