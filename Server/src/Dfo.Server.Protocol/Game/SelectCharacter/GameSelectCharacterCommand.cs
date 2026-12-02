using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

public sealed record GameSelectCharacterCommand(NetworkDispatchContext Dispatch, SelectCharacterRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

/// <summary>Hands the selection to the session entry coordinator, which owns every step of it.</summary>
internal sealed class GameSelectCharacterCommandHandler(SessionEntryCoordinator coordinator)
    : ICommandHandler<GameSelectCharacterCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext execution, GameSelectCharacterCommand command,
        CancellationToken cancellationToken)
    {
        await coordinator.EnterAsync(execution, command.Dispatch, command.Input, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
