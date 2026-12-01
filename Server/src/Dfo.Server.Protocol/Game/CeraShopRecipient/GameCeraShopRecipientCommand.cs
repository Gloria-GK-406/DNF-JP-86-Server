using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.CeraShopRecipient;

internal sealed record GameCeraShopRecipientCommand(NetworkDispatchContext Dispatch, CeraShopRecipientRequest Request)
    : IProtocolCommand<CeraShopRecipientResponse>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class GameCeraShopRecipientCommandHandler(
    ISelectedSessionDomainService sessions,
    ICharacterIdentityQueryDomainService identities,
    ICommandWorkUnits units,
    IGameCommandOutbox outbox) : ICommandHandler<GameCeraShopRecipientCommand, CeraShopRecipientResponse>
{
    public async ValueTask<CeraShopRecipientResponse> HandleAsync(CommandExecutionContext execution,
        GameCeraShopRecipientCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var response = new CeraShopRecipientResponse(null, CeraShopRecipientError.Unavailable);
        if (command.Request.Name is { } name
            && sessions.FindByConnection(connection.ConnectionId) is { } sender
            && sessions.IsInWorld(sender))
        {
            var participant = new SelectedSessionRecipient(sender, connection, command.Request.Metadata);
            response = await units.ReadOnlyAsync(execution, new("CeraShopRecipient", [participant]), async token =>
            {
                var target = await identities.FindByNameAsync(name, token).ConfigureAwait(false);
                if (target is null)
                    return new CeraShopRecipientResponse(null, CeraShopRecipientError.NotFound);

                return target.Character == sender.CharacterId
                    ? new CeraShopRecipientResponse(null, CeraShopRecipientError.Self)
                    : new CeraShopRecipientResponse(target);
            }, ct).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection.ConnectionId, response, ct).ConfigureAwait(false);
        return response;
    }
}
