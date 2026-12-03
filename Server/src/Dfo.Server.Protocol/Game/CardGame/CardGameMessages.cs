using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.CardGame;

internal sealed record CardGameRequest(GameMessageMetadata Metadata, CardGameMove? Move) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameCardGame;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.None;
}
internal sealed record CardGameCompoundRequest(GameMessageMetadata Metadata, BusinessSlot? First, BusinessSlot? Second)
    : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameCardGameCompound;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class CardGameDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 50) return new CardGameRequest(metadata, null);
        var action = BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
        if (action is < 1 or > 4) return new CardGameRequest(metadata, null);
        var cards = new int[5];
        for (var i = 0; i < cards.Length; i++)
            cards[i] = BinaryPrimitives.ReadInt32LittleEndian(body[(22 + i * 4)..]);
        return new CardGameRequest(metadata, new((CardGameAction)action, BinaryPrimitives.ReadInt32LittleEndian(body[18..]),
            cards, BinaryPrimitives.ReadInt32LittleEndian(body[42..]), BinaryPrimitives.ReadInt32LittleEndian(body[46..])));
    }
}

internal sealed class CardGameCompoundDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 22
            ? new CardGameCompoundRequest(metadata, ReadSlot(body[14..]), ReadSlot(body[18..]))
            : new CardGameCompoundRequest(metadata, null, null);

    private static BusinessSlot? ReadSlot(ReadOnlySpan<byte> source)
    {
        var index = BinaryPrimitives.ReadInt32LittleEndian(source);
        if (index < 0 || index > ushort.MaxValue) return null;
        try { return A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, index)); }
        catch (InventorySlotMappingException) { return null; }
    }
}

internal sealed record CardGameReply(CardGameTurn? Turn) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCardGame;
}
internal sealed record CardGameCompoundReply(CardGameCompoundReceipt? Receipt, byte Error = 0x13) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCardGameCompound;
}

internal sealed class CardGameReplyEncoder : GameCmdMessageEncoder<CardGameReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CardGameReply message)
    {
        if (message.Turn is not { } turn) return OnePayload(message, GameCmdEnvelope.Refuse(0x11));
        var body = new byte[69];
        body[0] = 1;
        Write(5, (int)turn.Action);
        for (var i = 0; i < turn.Player.Length; i++) Write(9 + i * 4, turn.Player[i]);
        for (var i = 0; i < turn.Opponent.Length; i++) Write(29 + i * 4, turn.Opponent[i]);
        Write(49, turn.RoundResult);
        Write(53, turn.MatchResult);
        Write(57, turn.PlayerIndex);
        Write(61, turn.EnemyCard);
        Write(65, turn.EnemyIndex);
        return OnePayload(message, body);

        void Write(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset), value);
    }
}

internal sealed class CardGameCompoundReplyEncoder : GameCmdMessageEncoder<CardGameCompoundReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CardGameCompoundReply message)
    {
        if (message.Receipt is not { } result) return OnePayload(message, GameCmdEnvelope.Refuse(message.Error));
        var body = new byte[18];
        body[0] = 1;
        body[5] = result.Upgraded ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(6), result.Result);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(10), result.First);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), result.Second);
        return OnePayload(message, body);
    }
}

internal sealed record CardGameStatusMessage(CardGameStatus Status) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0499;
    internal override byte[] EncodeBody()
    {
        var state = Status.Progress;
        var body = new byte[51];
        for (var i = 0; i < 5; i++) body[i] = checked((byte)state.Attempts[i]);
        Status.RewardFlags.CopyTo(body, 5);
        Write(15, state.DailyWins);
        Write(19, state.SpecialWins);
        for (var i = 0; i < 5; i++) Write(23 + i * 4, state.WinsByDifficulty[i]);
        Write(43, state.Compounds);
        Write(47, state.CompletedGames);
        return body;

        void Write(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset), value);
    }
}

internal sealed record CardGameNpcMessage(CardGameEntrance Entrance, bool Visible)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x027F;
    internal override byte[] EncodeBody()
    {
        // The client resolves the NPC and role declarations from its own PVF.
        var text = string.Create(CultureInfo.InvariantCulture,
            $"[map]{Entrance.Town} {Entrance.Area}[/map][npc]{CardGameEntrance.NativeNpcId} `right` {Entrance.X} {Entrance.Y} 0[/npc]");
        var script = Encoding.ASCII.GetBytes(text);
        var body = new byte[5 + script.Length];
        body[0] = Visible ? (byte)1 : (byte)2;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), script.Length);
        script.CopyTo(body, 5);
        return body;
    }
}
