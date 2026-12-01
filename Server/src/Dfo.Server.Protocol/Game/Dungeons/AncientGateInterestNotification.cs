using System.Buffers.Binary;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.Dungeons;

internal sealed record AncientGateInterestNotification(uint Value) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAncientGateInterest;
}

internal sealed class AncientGateInterestEncoder : GameNotiMessageEncoder<AncientGateInterestNotification>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AncientGateInterestNotification message)
    {
        var body = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(body, message.Value);
        return OnePayload(GameProtocol.AncientGateInterestNotificationType, body);
    }
}
