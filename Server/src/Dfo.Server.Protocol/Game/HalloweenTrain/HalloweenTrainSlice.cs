using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.HalloweenTrain;

internal sealed record HalloweenTrainResultRequest(GameMessageMetadata Metadata, uint Sections, uint CandyCarts)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameHalloweenTrainResult;
}

internal sealed class HalloweenTrainResultDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 22 ? new HalloweenTrainResultRequest(metadata,
            BinaryPrimitives.ReadUInt32LittleEndian(body[14..]), BinaryPrimitives.ReadUInt32LittleEndian(body[18..])) : null;
}

internal sealed record HalloweenTrainResultAck(bool Accepted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHalloweenTrainResultAck;
}

internal sealed class HalloweenTrainResultEncoder : GameCmdMessageEncoder<HalloweenTrainResultAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HalloweenTrainResultAck message) =>
        OnePayload(message, message.Accepted ? new byte[] { 1 } : new byte[] { 0, 0 });
}

internal sealed record HalloweenTrainResultCommand(NetworkDispatchContext Dispatch, HalloweenTrainResultRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class HalloweenTrainResultHandler(ICommandBus commands)
    : ClientMessageHandler<HalloweenTrainResultRequest>, IProtocolCommandMessageHandler<HalloweenTrainResultCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, HalloweenTrainResultRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new HalloweenTrainResultCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class HalloweenTrainResultCommandHandler(
    ISelectedSessionDomainService sessions, IHalloweenTrainDomainService train, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<HalloweenTrainResultCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, HalloweenTrainResultCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort)
            return false;

        var at = clock.GetUtcNow();
        var result = await units.WriteAsync(context, new("halloween-train-result", [new(session, connection, input.Metadata)]),
            async (_, token) => new Settlement(await train.SettleAsync(session.CharacterId, input.Sections, input.CandyCarts, at, token)
                .ConfigureAwait(false)), ct).ConfigureAwait(false);
        await outbox.RegisterCmdAsync(connection.ConnectionId, new HalloweenTrainResultAck(result.Accepted), ct).ConfigureAwait(false);
        return result.Accepted;
    }

    private sealed record Settlement(bool Accepted);
}

internal static class HalloweenTrainRegistration
{
    public static IServiceCollection AddHalloweenTrainSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<HalloweenTrainResultDecoder>(ClientMessageType.GameHalloweenTrainResult);
        services.AddGameCmdMessageEncoder<HalloweenTrainResultAck, HalloweenTrainResultEncoder>();
        services.AddProtocolCommandHandler<HalloweenTrainResultCommand, bool, HalloweenTrainResultCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameHalloweenTrainResult, typeof(HalloweenTrainResultRequest)));
        services.RegisterProtocolMessageHandler<HalloweenTrainResultHandler, HalloweenTrainResultRequest, HalloweenTrainResultCommand>(
            ClientMessageType.GameHalloweenTrainResult);
        return services;
    }
}
