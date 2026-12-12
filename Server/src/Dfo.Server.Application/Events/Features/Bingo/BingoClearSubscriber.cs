using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear the character took part in counts toward the bingo board. As before the move out of settlement,
/// a clear pushes nothing to the client.
/// </summary>
internal sealed class BingoClearSubscriber(IBingoDomainService bingo, IEventService events)
    : ManagedEventClearProgressSubscriber<BingoEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await bingo.RecordClearAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
