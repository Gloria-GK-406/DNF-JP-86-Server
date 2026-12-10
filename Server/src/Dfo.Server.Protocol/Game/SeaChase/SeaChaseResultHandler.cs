using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal sealed class SeaChaseResultHandler(ICommandBus commands)
    : ClientMessageHandler<SeaChaseResultReport>, IProtocolCommandMessageHandler<GameSeaChaseResultCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, SeaChaseResultReport message, CancellationToken cancellationToken) =>
        _ = await commands.SendAsync(new GameSeaChaseResultCommand(context, message), cancellationToken).ConfigureAwait(false);
}
