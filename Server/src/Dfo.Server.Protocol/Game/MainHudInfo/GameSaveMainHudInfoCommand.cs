using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MainHudInfo;

internal sealed record GameSaveMainHudInfoCommand(NetworkDispatchContext Dispatch, MainHudInfoRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameSaveMainHudInfoCommandHandler(IOnlineUserQueryDomainService users,
    ISelectedSessionDomainService sessions, IClientSettingsDomainService settings, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameSaveMainHudInfoCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameSaveMainHudInfoCommand command, CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)) return false;

        var connection = command.Dispatch.Connection;
        if (!users.TryGetByConnection(connection.ConnectionId, out var user) || user?.AccountId is not { } account)
            return false;

        var saved = false;
        if (input.Payload is { } payload)
        {
            var selected = sessions.FindByConnection(connection.ConnectionId);
            var origin = new ClientSettingsOrigin(user.SessionIdentity, account, user.Generation, selected);
            saved = await units.WriteAsync(context, new("SaveMainHudInfo",
                selected is { } session ? [new(session, connection, input.Metadata)] : []),
                (_, token) => settings.SaveMainHudAsync(origin, payload, token), ct).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection.ConnectionId, new MainHudInfoResponse(saved ? input.Payload : null), ct).ConfigureAwait(false);
        return saved;
    }
}
