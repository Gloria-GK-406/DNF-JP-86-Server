using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.Trade;

/// <summary>A trade the departure closed is announced as the expiry task announces one: unsettled, to the side still here.</summary>
/// <remarks>
/// Delivered after the leaver's session has ended, so the closure's own in-world check leaves it out, as it did when
/// the expiry task found the trade a second later.
/// </remarks>
internal sealed class PlayerTradeDepartureNoticeProjection(ISelectedSessionDomainService sessions, IGameCommandOutbox outbox,
    ICharacterInventoryEntryDomainService inventories, IAccountInventoryEntryDomainService accounts, TimeProvider clock)
    : SessionDepartureNoticeProjection<PlayerTradeDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.General;

    protected override async ValueTask ProjectAsync(IReadOnlyList<PlayerTradeDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await TradeProjection.SendClosureAsync(sessions, outbox, inventories, accounts, clock, notice.Trade, false,
                cancellationToken).ConfigureAwait(false);
    }
}
