using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.Mahjong;

internal static class MahjongWire
{
    internal const ushort Draw = 0x0457;
    internal const ushort Discard = 0x0458;

    internal static MahjongAction Action(ushort type) => type switch
    {
        unchecked((ushort)ClientMessageType.GameMahjongStart) => MahjongAction.Start,
        Draw => MahjongAction.Draw,
        Discard => MahjongAction.Discard,
        _ => throw new InvalidDataException($"Unknown Mahjong CMD 0x{type:X4}."),
    };

    internal static void WriteTiles(Span<byte> output, byte[] tiles)
    {
        for (var i = 0; i < tiles.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(output[(i * sizeof(int))..], tiles[i]);
    }
}

internal sealed record MahjongRequest(GameMessageMetadata Metadata, MahjongAction Action, byte Value) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameMahjongStart;
}

internal sealed class MahjongDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 15
        ? new MahjongRequest(metadata, MahjongWire.Action(metadata.Type), body[14])
        : null;
}

internal sealed record MahjongResponse(ushort Type, MahjongAction Action, MahjongBoard? Board) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStateSynchronization;
}

internal sealed class MahjongResponseEncoder : GameCmdMessageEncoder<MahjongResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MahjongResponse message)
    {
        if (message.Board is null && message.Action == MahjongAction.Draw)
            return OnePayload(message.Type, GameCmdEnvelope.Refuse(0));

        if (message.Action != MahjongAction.Start)
        {
            var result = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(result, message.Board is null ? 1 : 0);
            return OnePayload(message.Type, GameCmdEnvelope.Accept(result));
        }

        var start = new byte[61];
        if (message.Board is { } board)
        {
            start[4] = checked((byte)board.Round);
            MahjongWire.WriteTiles(start.AsSpan(5), board.Tiles);
        }
        else
        {
            // The inner error reaches the window's request-unlock path.
            BinaryPrimitives.WriteInt32LittleEndian(start, 1);
        }
        return OnePayload(message.Type, GameCmdEnvelope.Accept(start));
    }
}

internal sealed record MahjongCountMessage(int Count, bool Prompt = false) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0445;

    // The client invokes its window callback only for [1,0]; ordinary updates use [n,1].
    internal override byte[] EncodeBody() => [checked((byte)Count), Prompt ? (byte)0 : (byte)1];
}

internal sealed record MahjongHandMessage(MahjongBoard Board) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0446;

    internal override byte[] EncodeBody()
    {
        var body = new byte[72];
        body[0] = (byte)Board.Outcome;
        body[1] = checked((byte)Board.DrawsLeft);
        MahjongWire.WriteTiles(body.AsSpan(2, 56), Board.Tiles);
        Board.Groups.CopyTo(body, 58);
        return body;
    }
}
