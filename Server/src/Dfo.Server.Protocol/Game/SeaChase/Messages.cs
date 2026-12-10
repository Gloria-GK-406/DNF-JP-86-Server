using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal sealed record SeaChaseResultReport(GameMessageMetadata Metadata, uint ParticipantCount) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSeaChaseResult;
}

internal sealed record SeaChaseResultAccepted : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSeaChaseResult;
}
