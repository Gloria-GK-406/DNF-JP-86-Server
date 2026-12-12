using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear counts toward the day's recommended clear tiers; an earned tier is mailed by its own subscriber.
/// A clear pushes nothing to the client.
/// </summary>
internal sealed class RecommendedClearSubscriber(IRecommendedClearDomainService recommended, IEventService events)
    : ManagedEventClearProgressSubscriber<RecommendedClearEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await recommended.RecordAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
