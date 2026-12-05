using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Dungeons;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.HerasTrial;

public sealed record HerasTrapRequest(GameMessageMetadata Metadata, bool IsEmpty) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameHerasTrap;
}

internal sealed class HerasTrapDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new HerasTrapRequest(metadata, body.IsEmpty);
}

internal sealed record HerasTrapReply(HerasTrapResult? Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHerasTrap;
}

internal sealed class HerasTrapEncoder : GameCmdMessageEncoder<HerasTrapReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HerasTrapReply message) =>
        OnePayload(message, message.Result is { } result
            ? GameCmdEnvelope.Accept([result.Gate.Target.X, result.Gate.Target.Y, result.IsShortRoute ? (byte)0 : (byte)1])
            : GameCmdEnvelope.Refuse(0));
}

public sealed class HerasTrapHandler(ICommandBus commands)
    : ClientMessageHandler<HerasTrapRequest>, IProtocolCommandMessageHandler<GameHerasTrapCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, HerasTrapRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameHerasTrapCommand(context, message), ct).ConfigureAwait(false);
}

public sealed record GameHerasTrapCommand(NetworkDispatchContext Dispatch, HerasTrapRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameHerasTrapCommandHandler(ISelectedSessionDomainService sessions, IDungeonRunQueryDomainService runs,
    DungeonRunDeliveryRegistry deliveries, IHerasTrapDomainService traps, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameHerasTrapCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameHerasTrapCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        var session = sessions.FindByConnection(connection);
        if (session is null || !sessions.IsInWorld(session) || GameRequestFreshness.IsStale(command.Input.Metadata))
            return false;
        var expected = runs.Find(session.CharacterId);
        var reply = command.Input.IsEmpty && expected is not null
            ? await units.WriteAsync(execution, new("ActivateHerasTrap", []), (_, _) =>
                ValueTask.FromResult(new HerasTrapReply(sessions.IsInWorld(session) && deliveries.Find(expected.RunId).Contains(session)
                    ? traps.StageActivation(session.CharacterId, expected.RunId, expected.RoomVersion) : null)), ct).ConfigureAwait(false)
            : new HerasTrapReply(null);
        if (!sessions.IsInWorld(session))
            return false;
        await outbox.RegisterSessionCmdAsync(session, reply, ct).ConfigureAwait(false);
        return reply.Result is not null;
    }
}

internal static class HerasTrapRegistration
{
    internal static void AddHerasTrapSlice(IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<HerasTrapDecoder>(ClientMessageType.GameHerasTrap);
        services.AddGameCmdMessageEncoder<HerasTrapReply, HerasTrapEncoder>();
        services.AddProtocolCommandHandler<GameHerasTrapCommand, bool, GameHerasTrapCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameHerasTrap, typeof(HerasTrapRequest)));
        services.RegisterProtocolMessageHandler<HerasTrapHandler, HerasTrapRequest, GameHerasTrapCommand>(ClientMessageType.GameHerasTrap);
    }
}
