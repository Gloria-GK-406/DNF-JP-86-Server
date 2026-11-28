using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EmblemOperations;

internal sealed class EmblemOperationHandler(ICommandBus commands)
    : ClientMessageHandler<EmblemOperationRequest>, IProtocolCommandMessageHandler<GameEmblemOperationCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, EmblemOperationRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameEmblemOperationCommand(context, message), ct).ConfigureAwait(false);
}

internal static class EmblemOperationRegistration
{
    internal static void AddEmblemOperationSlice(this IServiceCollection services)
    {
        const ClientMessageType compound = ClientMessageType.GameCompoundEmblem;
        const ClientMessageType collect = ClientMessageType.GameCollectEmblem;
        services.AddGameCmdMessageDecoder<EmblemOperationDecoder>(ClientMessageType.GameCompoundEmblem);
        services.AddGameCmdMessageDecoder<EmblemOperationDecoder>(ClientMessageType.GameCollectEmblem);
        services.AddGameCmdMessageEncoder<EmblemOperationReply, EmblemOperationEncoder>();
        services.AddProtocolCommandHandler<GameEmblemOperationCommand, bool, GameEmblemOperationCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(compound, typeof(EmblemOperationRequest)),
            new ProtocolCommandMessageBinding(collect, typeof(EmblemOperationRequest)));
        services.RegisterProtocolMessageHandler<EmblemOperationHandler, EmblemOperationRequest, GameEmblemOperationCommand>(compound);
        services.RegisterProtocolMessageHandler<EmblemOperationHandler, EmblemOperationRequest, GameEmblemOperationCommand>(collect);
    }
}
