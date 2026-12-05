using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SequentialDungeonInfo;

public sealed record SequentialDungeonInfoRequest(GameMessageMetadata Metadata, int SequenceKey) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSequentialDungeonInfo;
}

internal sealed class SequentialDungeonInfoDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == sizeof(int) ? new SequentialDungeonInfoRequest(metadata, BinaryPrimitives.ReadInt32LittleEndian(body)) : null;
}

internal sealed record SequentialDungeonInfoMessage(int SequenceKey, byte Progress) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSequentialDungeonInfo;
}

internal sealed class SequentialDungeonInfoEncoder : GameNotiMessageEncoder<SequentialDungeonInfoMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SequentialDungeonInfoMessage message)
    {
        var body = new byte[9];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.SequenceKey);
        body[4] = message.Progress;
        return OnePayload(message, body);
    }
}

public sealed record GameSequentialDungeonInfoCommand(NetworkDispatchContext Dispatch,
    SequentialDungeonInfoRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class SequentialDungeonInfoHandler(ICommandBus commands) : ClientMessageHandler<SequentialDungeonInfoRequest>,
    IProtocolCommandMessageHandler<GameSequentialDungeonInfoCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        SequentialDungeonInfoRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSequentialDungeonInfoCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameSequentialDungeonInfoCommandHandler(ISelectedSessionDomainService sessions,
    IRoundTableDungeonDomainService activity, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameSequentialDungeonInfoCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSequentialDungeonInfoCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var sequenceKey = command.Input.SequenceKey;
        if (sequenceKey is not (RoundTableDungeonState.NormalSequence or RoundTableDungeonState.GuildSequence)
            || sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;

        var progress = await units.ReadOnlyAsync(execution, new("round-table-progress", []), async token =>
        {
            var state = await activity.ReadStateAsync(session.CharacterId, clock.GetUtcNow(), token).ConfigureAwait(false);
            return (sequenceKey == RoundTableDungeonState.NormalSequence ? state?.NormalProgress : state?.GuildProgress) ?? 0;
        }, ct).ConfigureAwait(false);
        return await outbox.RegisterSessionNotiWithOutcomeAsync(session,
            new SequentialDungeonInfoMessage(sequenceKey, progress), ct).ConfigureAwait(false);
    }
}

internal static class SequentialDungeonInfoRegistration
{
    internal static void AddSequentialDungeonInfoSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<SequentialDungeonInfoDecoder>(ClientMessageType.GameSequentialDungeonInfo);
        services.AddGameNotiMessageEncoder<SequentialDungeonInfoMessage, SequentialDungeonInfoEncoder>();
        services.AddProtocolCommandHandler<GameSequentialDungeonInfoCommand, bool, GameSequentialDungeonInfoCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSequentialDungeonInfo, typeof(SequentialDungeonInfoRequest)));
        services.RegisterProtocolMessageHandler<SequentialDungeonInfoHandler, SequentialDungeonInfoRequest,
            GameSequentialDungeonInfoCommand>(ClientMessageType.GameSequentialDungeonInfo);
    }
}
