using System.Buffers.Binary;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.Dungeons;

internal sealed record HellPartyInterestNotification(uint Value) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHellPartyInterest;
}

internal sealed class HellPartyInterestEncoder : GameNotiMessageEncoder<HellPartyInterestNotification>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HellPartyInterestNotification message)
    {
        var body = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(body, message.Value);
        return OnePayload(GameProtocol.HellPartyInterestNotificationType, body);
    }
}
