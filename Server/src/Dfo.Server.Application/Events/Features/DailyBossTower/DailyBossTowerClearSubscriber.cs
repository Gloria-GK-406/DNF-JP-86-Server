using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.World.BossTower;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear counts toward the day's boss tower tickets; the ticket refresh rides the tower's own progress
/// event, so this subscriber asks for none.
/// </summary>
internal sealed class DailyBossTowerClearSubscriber(IDailyBossTowerDomainService tower, IEventService events)
    : ManagedEventClearProgressSubscriber<DailyBossTowerEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await tower.RecordRecommendedClearAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
