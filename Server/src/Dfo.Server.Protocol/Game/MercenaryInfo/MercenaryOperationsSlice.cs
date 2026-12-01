using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MercenaryInfo;

public sealed record MercenaryDispatchRequest(GameMessageMetadata Metadata, CharacterId Character, byte Area, byte Period)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameMercenaryDispatch;
}

public sealed record MercenaryReturnRequest(GameMessageMetadata Metadata, CharacterId Character, byte Purpose)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameMercenaryReturn;
}

internal sealed record MercenaryDispatchResponse(CharacterId Character, byte Area, byte Period, bool Accepted)
    : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMercenaryDispatch;
}

internal sealed record MercenaryReturnResponse(CharacterId Character, MercenarySettlement? Settlement) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameMercenaryReturn;
}

internal sealed class MercenaryDispatchDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 6 ? new MercenaryDispatchRequest(metadata, new(BinaryPrimitives.ReadInt32LittleEndian(body)),
            body[4], body[5]) : null;
}

internal sealed class MercenaryReturnDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 5 ? new MercenaryReturnRequest(metadata, new(BinaryPrimitives.ReadInt32LittleEndian(body[1..])),
            body[0]) : null;
}

internal sealed class MercenaryDispatchEncoder : GameCmdMessageEncoder<MercenaryDispatchResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MercenaryDispatchResponse message)
    {
        if (!message.Accepted)
            return OnePayload(message, GameCmdEnvelope.Refuse(0x15));
        Span<byte> payload = stackalloc byte[6];
        BinaryPrimitives.WriteInt32LittleEndian(payload, message.Character.Value);
        payload[4] = message.Area;
        payload[5] = message.Period;
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

internal sealed class MercenaryReturnEncoder : GameCmdMessageEncoder<MercenaryReturnResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(MercenaryReturnResponse message)
    {
        if (message.Settlement is not { } result)
            return OnePayload(message, GameCmdEnvelope.Refuse(0x07));
        Span<byte> payload = stackalloc byte[14];
        payload[0] = result.State;
        BinaryPrimitives.WriteInt32LittleEndian(payload[1..], message.Character.Value);
        BinaryPrimitives.WriteInt32LittleEndian(payload[5..], result.ItemId);
        BinaryPrimitives.WriteInt32LittleEndian(payload[9..], result.ItemId > 0 ? 1 : 0);
        payload[13] = result.HasReward ? (byte)1 : (byte)0;
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

public sealed record GameMercenaryDispatchCommand(NetworkDispatchContext Dispatch, MercenaryDispatchRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed record GameMercenaryReturnCommand(NetworkDispatchContext Dispatch, MercenaryReturnRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameMercenaryDispatchCommandHandler(ISelectedSessionDomainService sessions,
    IMercenaryExpeditionDomainService expeditions, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameMercenaryDispatchCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameMercenaryDispatchCommand command,
        CancellationToken ct)
    {
        var request = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(request.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor)
            || actor.ListenerPort != connection.ListenerPort)
            return false;

        var accepted = request.Character.Value > 0 && await units.WriteAsync(execution,
            new("mercenary-dispatch", [new(actor, connection, request.Metadata)]),
            (_, token) => expeditions.DispatchAsync(actor.AccountId, request.Character, request.Area, request.Period, token),
            ct).ConfigureAwait(false);
        await outbox.RegisterBatchAsync(connection, [new MercenaryDispatchResponse(
            request.Character, request.Area, request.Period, accepted)], ct).ConfigureAwait(false);
        return accepted;
    }
}

internal sealed class GameMercenaryReturnCommandHandler(ISelectedSessionDomainService sessions,
    IMercenaryExpeditionDomainService expeditions, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameMercenaryReturnCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameMercenaryReturnCommand command,
        CancellationToken ct)
    {
        var request = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(request.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor)
            || actor.ListenerPort != connection.ListenerPort)
            return false;

        var response = request.Character.Value > 0 && request.Purpose <= 1
            ? await units.WriteAsync(execution, new("mercenary-settle", [new(actor, connection, request.Metadata)]),
                async (_, token) => new MercenaryReturnResponse(request.Character,
                    await expeditions.SettleAsync(actor.AccountId, actor.CharacterId, request.Character,
                        request.Purpose == 1, token).ConfigureAwait(false)), ct).ConfigureAwait(false)
            : new MercenaryReturnResponse(request.Character, null);
        await outbox.RegisterBatchAsync(connection, [response], ct)
            .ConfigureAwait(false);
        return response.Settlement is not null;
    }
}

public sealed class MercenaryDispatchHandler(ICommandBus commands)
    : ClientMessageHandler<MercenaryDispatchRequest>, IProtocolCommandMessageHandler<GameMercenaryDispatchCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, MercenaryDispatchRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameMercenaryDispatchCommand(context, message), ct).ConfigureAwait(false);
}

public sealed class MercenaryReturnHandler(ICommandBus commands)
    : ClientMessageHandler<MercenaryReturnRequest>, IProtocolCommandMessageHandler<GameMercenaryReturnCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, MercenaryReturnRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameMercenaryReturnCommand(context, message), ct).ConfigureAwait(false);
}
