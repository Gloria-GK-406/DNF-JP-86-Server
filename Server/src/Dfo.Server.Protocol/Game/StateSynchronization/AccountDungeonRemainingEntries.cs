using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

internal sealed record AccountDungeonRemainingEntries(int DungeonId, byte Count) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAccountDungeonRemainingEntries;
}

internal sealed class AccountDungeonRemainingEntriesEncoder : GameNotiMessageEncoder<AccountDungeonRemainingEntries>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AccountDungeonRemainingEntries message)
    {
        var body = new byte[5];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.DungeonId);
        body[4] = message.Count;
        return OnePayload(message, body);
    }
}
