using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>A paid ordinary clear counts toward the pair puzzle's flips; the rules decide whether it is recommended.</summary>
internal sealed class PairPuzzleClearSubscriber(IPairPuzzleDomainService puzzle, IEventService events)
    : ManagedEventClearProgressSubscriber<PairPuzzleEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        puzzle.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct);
}
