using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid ordinary clear earns adventurer training points. The state is shown only while the character stands in
/// the activity town, never in the dungeon being settled, so a clear pushes nothing.
/// </summary>
internal sealed class AdventurerTrainingClearSubscriber(IAdventurerTrainingDomainService training, IEventService events)
    : ManagedEventClearProgressSubscriber<AdventurerTrainingEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await training.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct)
            .ConfigureAwait(false);
        return false;
    }
}
