using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal sealed class SeaChaseResultHandler(ILogger<SeaChaseResultHandler> logger)
    : ClientMessageHandler<SeaChaseResultReport>
{
    protected override ValueTask HandleMessageAsync(
        NetworkDispatchContext context, SeaChaseResultReport message, CancellationToken cancellationToken)
    {
        // The director can send MOVE_MAP first. Correlate the inbound frames before using the count
        // to authorize movement or rewards.
        logger.LogDebug("Sea chase result connection={ConnectionId} sequence={Sequence} ordinal={Ordinal} participants={ParticipantCount}",
            context.Connection.ConnectionId, message.Metadata.Sequence, message.Metadata.InboundOrdinal, message.ParticipantCount);
        return ValueTask.CompletedTask;
    }
}
