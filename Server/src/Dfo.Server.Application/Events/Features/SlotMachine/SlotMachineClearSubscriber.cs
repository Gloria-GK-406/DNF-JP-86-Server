using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid ordinary clear counts toward the day's slot machine plays. The client participant refreshes only on
/// the activity's own configuration change, so a clear pushes nothing.
/// </summary>
internal sealed class SlotMachineClearSubscriber(ISlotMachineDomainService game, IEventService events)
    : ManagedEventClearProgressSubscriber<SlotMachineEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await game.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct)
            .ConfigureAwait(false);
        return false;
    }
}
