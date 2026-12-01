using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game;

/// <summary>The account HUD table returned after saving or replayed during Game login.</summary>
internal sealed record MainHudInfoResponse(byte[]? Payload) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMainHudInfo;
}
