using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.AccountStriker;

public sealed record GameAccountStrikerSkillInfoCommand(NetworkDispatchContext Dispatch, AccountStrikerSkillInfoRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class GameAccountStrikerSkillInfoCommandHandler(
    ISelectedSessionDomainService sessions,
    IAccountStrikerSkillQueryDomainService striker,
    ICommandWorkUnits units,
    IGameCommandOutbox outbox) : ICommandHandler<GameAccountStrikerSkillInfoCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, GameAccountStrikerSkillInfoCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;

        var connection = command.Dispatch.Connection;
        var response = new AccountStrikerSkillInfoResponse(0, null);
        if (request.RosterPosition is { } position
            && sessions.TryGetInWorld(connection.ConnectionId, out var session)
            && session.ListenerPort == connection.ListenerPort)
        {
            var recipient = new SelectedSessionRecipient(session, connection, request.Metadata);
            response = await units.ReadOnlyAsync(context, new("account-striker-skills", [recipient]), async token =>
                new AccountStrikerSkillInfoResponse(position,
                    await striker.ReadAsync(session.AccountId, session.CharacterId, position, token).ConfigureAwait(false)),
                ct).ConfigureAwait(false);

            if (!sessions.IsInWorld(session))
                return false;
        }

        await outbox.RegisterBatchAsync(connection, [response], ct).ConfigureAwait(false);
        return response.Page is not null;
    }
}
