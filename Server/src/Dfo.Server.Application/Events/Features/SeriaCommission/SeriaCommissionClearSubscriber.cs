using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear counts toward the character's Seria commission, mailing the completion gift on the last one.
/// A clear pushes nothing to the client.
/// </summary>
internal sealed class SeriaCommissionClearSubscriber(ISeriaCommissionDomainService commission, IEventService events)
    : ManagedEventClearProgressSubscriber<SeriaCommissionEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await commission.RecordClearAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
