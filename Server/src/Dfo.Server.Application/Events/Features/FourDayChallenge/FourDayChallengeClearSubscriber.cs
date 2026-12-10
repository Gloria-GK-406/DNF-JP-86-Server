using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>A paid ordinary clear counts toward the four-day challenge; the rules decide whether it is recommended.</summary>
internal sealed class FourDayChallengeClearSubscriber(IFourDayChallengeDomainService challenge, IEventService events)
    : ManagedEventClearProgressSubscriber<FourDayChallengeEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        challenge.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct);
}
