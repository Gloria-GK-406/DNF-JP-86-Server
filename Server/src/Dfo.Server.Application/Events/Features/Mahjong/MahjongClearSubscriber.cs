using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid ordinary clear counts toward the day's mahjong attempts. The client participant refreshes only on the
/// activity's own configuration change, so a clear pushes nothing.
/// </summary>
internal sealed class MahjongClearSubscriber(IMahjongDomainService mahjong, IEventService events)
    : ManagedEventClearProgressSubscriber<MahjongEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true };

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await mahjong.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct)
            .ConfigureAwait(false);
        return false;
    }
}
