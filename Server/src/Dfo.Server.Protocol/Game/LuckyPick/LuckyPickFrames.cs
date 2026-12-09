using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.LuckyPick;

internal sealed record LuckyPickRequest(GameMessageMetadata Metadata, ClientMessageType MessageType, ushort Cell = 0)
    : IClientNetworkMessage;

internal sealed class LuckyPickDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var kind = (ClientMessageType)((metadata.Selector << 16) | metadata.Type);
        return kind switch
        {
            ClientMessageType.GameGetLuckyPickBoard or ClientMessageType.GameRefreshLuckyPickChance when body.IsEmpty
                => new LuckyPickRequest(metadata, kind),
            ClientMessageType.GameDrawLuckyPick when body.Length == 2
                => new LuckyPickRequest(metadata, kind, BinaryPrimitives.ReadUInt16LittleEndian(body)),
            _ => null,
        };
    }
}

internal sealed record LuckyPickBoardMessage(LuckyPickBoard? Board) : GameStateSynchronizationMessage, IGameCmdMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ClientMessageType.GameGetLuckyPickBoard);

    internal override byte[] EncodeBody()
    {
        if (Board is null) return [0, 2];
        var body = new byte[10 + 6 * Board.Revealed.Count];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), checked((ushort)Board.Remaining));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), checked((ushort)Board.Revealed.Count));
        for (var i = 0; i < Board.Revealed.Count; i++)
        {
            var row = body.AsSpan(5 + i * 6);
            var cell = Board.Revealed[i];
            BinaryPrimitives.WriteUInt16LittleEndian(row, cell.Key);
            BinaryPrimitives.WriteInt32LittleEndian(row[2..], cell.ItemId);
        }
        // The client looks up the next clear threshold in its paired PVF. Online stages stay untouched.
        if (Board.RecommendedProgress is { } progress)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(body.Length - 5), checked((ushort)progress.Clears));
            body[^1] = progress.Complete ? (byte)1 : (byte)0;
        }
        else
        {
            body[^1] = 1;
        }
        return body;
    }
}

internal sealed record LuckyPickDrawMessage(LuckyPickDraw Result) : GameStateSynchronizationMessage, IGameCmdMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ClientMessageType.GameDrawLuckyPick);

    internal override byte[] EncodeBody()
    {
        if (Result.Board is not { } board || Result.Revealed is not { } cell) return [0, 2];
        var body = new byte[11];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), checked((ushort)board.Remaining));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), cell.Key);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(5), 1);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), cell.ItemId);
        return body;
    }
}

internal sealed record LuckyPickChanceNotGrantedMessage : GameStateSynchronizationMessage, IGameCmdMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ClientMessageType.GameRefreshLuckyPickChance);
    internal override byte[] EncodeBody() => [0, 2];
}
