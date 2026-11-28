using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.ResetSkillCommands;

internal sealed record GameResetSkillCommands(NetworkDispatchContext Dispatch,
    ResetSkillCommandsRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameResetSkillCommandsHandler(ISelectedSessionDomainService sessions,
    ICharacterSkillLearningDomainService skills, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameResetSkillCommands, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameResetSkillCommands command,
        CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata))
            return false;

        var connection = command.Dispatch.Connection;
        var session = sessions.FindByConnection(connection.ConnectionId);
        var success = session is not null && sessions.IsInWorld(session)
            && await units.WriteAsync(execution, new("ResetSkillCommands", [new(session, connection, input.Metadata)]),
                (_, token) => skills.ResetCommandsAsync(session, token), ct).ConfigureAwait(false);

        await outbox.RegisterCmdAsync(connection.ConnectionId, new ResetSkillCommandsResponse(success), ct)
            .ConfigureAwait(false);
        return success;
    }
}
