using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game;

internal abstract record GameStateSynchronizationMessage : IGameServerMessage
{
    public virtual ServerMessageType MessageType => ServerMessageType.GameStateSynchronization;
    internal abstract ushort Type { get; }
    internal abstract byte[] EncodeBody();
}

internal sealed class GameCmdStateSynchronizationEncoder<TMessage>
    : GameCmdMessageEncoder<TMessage>
    where TMessage : GameStateSynchronizationMessage, IGameCmdMessage
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(TMessage message) =>
        OnePayload(message.Type, message.EncodeBody());
}

internal sealed class GameNotiStateSynchronizationEncoder<TMessage>
    : GameNotiMessageEncoder<TMessage>
    where TMessage : GameStateSynchronizationMessage, IGameNotiMessage
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(TMessage message) =>
        OnePayload(message.Type, message.EncodeBody());
}
