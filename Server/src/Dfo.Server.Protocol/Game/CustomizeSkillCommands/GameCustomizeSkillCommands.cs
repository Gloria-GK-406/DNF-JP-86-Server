using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.CustomizeSkillCommands;

internal sealed record GameCustomizeSkillCommands(NetworkDispatchContext Dispatch,
    CustomizeSkillCommandsRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameCustomizeSkillCommandsHandler(ISelectedSessionDomainService sessions,
    ICharacterSkillLearningDomainService skills, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameCustomizeSkillCommands, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameCustomizeSkillCommands command,
        CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata))
            return false;

        var connection = command.Dispatch.Connection;
        var session = sessions.FindByConnection(connection.ConnectionId);
        var success = session is not null && sessions.IsInWorld(session)
            && await units.WriteAsync(execution, new("CustomizeSkillCommands", [new(session, connection, input.Metadata)]),
                (_, token) => skills.SetCommandsAsync(session, input.Changes, token), ct).ConfigureAwait(false);

        await outbox.RegisterCmdAsync(connection.ConnectionId, new CustomizeSkillCommandsResponse(success), ct)
            .ConfigureAwait(false);
        return success;
    }
}
