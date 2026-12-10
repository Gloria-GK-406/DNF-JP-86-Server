using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>A paid ordinary clear counts toward the lucky balloon's weekly clears; the rules decide whether it is recommended.</summary>
internal sealed class LuckyBalloonClearSubscriber(ILuckyBalloonDomainService balloons, IEventService events)
    : ManagedEventClearProgressSubscriber<LuckyBalloonEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        balloons.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct);
}
