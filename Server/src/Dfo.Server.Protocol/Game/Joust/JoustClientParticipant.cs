using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.Joust;

internal sealed class JoustClientParticipant(IJoustProjectionDomainService joust) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken)
    {
        var state = await joust.ReadAsync(context.Session.CharacterId, context.At, cancellationToken).ConfigureAwait(false);
        return context.Moment == ManagedEventClientMoment.Entry
            ? [new(ManagedEventClientAnchor.EntryAfterSchedules, JoustPayloadCodec.Initialization(state))]
            : [new(ManagedEventClientAnchor.RefreshAfterSchedules, JoustPayloadCodec.Snapshot(state))];
    }
}
