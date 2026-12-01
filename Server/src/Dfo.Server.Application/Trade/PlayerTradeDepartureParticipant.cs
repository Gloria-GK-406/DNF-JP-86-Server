using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Trade;

namespace Dfo.Server.Application.Trade;

/// <summary>A leaving session's trade closes unsettled, and the other side is told in the departure.</summary>
/// <remarks>
/// Nothing was exchanged before settlement, so there is nothing to give back: closing is forgetting the negotiation.
/// The notice is the same closure the expiry task sends for a trade that stopped being usable.
/// </remarks>
internal sealed class PlayerTradeDepartureParticipant(IPlayerTradeDomainService trades) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(trades.Find(capture.Session) is { } trade ? new Close(trades, trade) : null);

    private sealed class Close(IPlayerTradeDomainService trades, IPlayerTradeSession trade) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (trades.Close(trade)) context.Notify(new PlayerTradeDepartureNotice(trade));
            return ValueTask.CompletedTask;
        }
    }
}
