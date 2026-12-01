using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Party;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultOpened(StreetAssaultBattle Battle) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultOpened;
}

internal sealed class StreetAssaultOpenedEncoder : GameNotiMessageEncoder<StreetAssaultOpened>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultOpened message)
    {
        var battle = message.Battle;
        var inviter = battle.Inviter.Session.WireUserId;
        var invitee = battle.Invitee.Session.WireUserId;
        var body = new byte[21];
        BinaryPrimitives.WriteUInt32LittleEndian(body, battle.Id);
        body[4] = battle.Area.TownId;
        body[5] = battle.Area.AreaId;
        body[6] = StreetAssaultWire.PeerType;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), inviter);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(9), invitee);
        body[11] = 2;
        body[12] = 0;
        body[13] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(14), inviter);
        body[16] = 1;
        body[17] = 2;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(18), invitee);
        // The street candidate supplies no entries in the second list.
        return OnePayload(message, body);
    }
}

internal sealed record StreetAssaultLoaded(ushort UserId) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultLoaded;
}

internal sealed class StreetAssaultLoadedEncoder : GameNotiMessageEncoder<StreetAssaultLoaded>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultLoaded message) =>
        OnePayload(message, new byte[] { (byte)message.UserId, (byte)(message.UserId >> 8) });
}

internal sealed record StreetAssaultStarted : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultStarted;
}

internal sealed class StreetAssaultStartedEncoder : GameNotiMessageEncoder<StreetAssaultStarted>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultStarted message) =>
        OnePayload(message, ReadOnlyMemory<byte>.Empty);
}

internal sealed record StreetAssaultFallen(ushort UserId) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultFallen;
}

internal sealed class StreetAssaultFallenEncoder : GameNotiMessageEncoder<StreetAssaultFallen>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultFallen message) =>
        OnePayload(message, new byte[] { (byte)message.UserId, (byte)(message.UserId >> 8) });
}

internal sealed record StreetAssaultEnded : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultEnded;
}

internal sealed class StreetAssaultEndedEncoder : GameNotiMessageEncoder<StreetAssaultEnded>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultEnded message) =>
        OnePayload(message, new byte[] { 0 });
}

internal sealed record StreetAssaultClosed(byte Weakness) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultClosed;
}

internal sealed class StreetAssaultClosedEncoder : GameNotiMessageEncoder<StreetAssaultClosed>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultClosed message) =>
        OnePayload(message, new byte[] { message.Weakness });
}
