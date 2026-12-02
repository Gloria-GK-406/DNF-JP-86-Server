using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Pvp;

/// <summary>The leaver leaves the duel room it holds a seat in; the departure reaches every sink once committed.</summary>
/// <remarks>
/// <para>
/// Leaving and settling are separate steps: a settlement that fails must not take the departure back with it and
/// leave a seat held by a session that is gone. The departure commits first; a battle nobody is left to acknowledge is
/// then settled in a step of its own. A settlement that fails is left to the deadline scheduler, which the departure
/// already made it due for, and is not a departure failure.
/// </para>
/// <para>
/// Once the departure has committed it is handed to every sink whatever the settlement did: a settlement whose
/// outcome is unknown hands it over as none and still fails the departure, so the scheduler finds the battle settled
/// or still waiting. Each sink is on its own.
/// </para>
/// <para>The room's other members see the departure end, settle or hand on the room, so they are in its footprint.</para>
/// </remarks>
internal sealed class PvpRoomDepartureParticipant(
    IPvpRoomDomainService rooms,
    IPvpSettlementDomainService settlement,
    IEnumerable<IPvpRoomDepartureSink> sinks,
    ILogger<PvpRoomDepartureParticipant> logger) : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.PvpRoom;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        if (SeatedRoom(capture.Session) is not { } room) return ValueTask.FromResult<ISessionDepartureAction?>(null);
        foreach (var member in room.Members) capture.Affects(member.Member.Session);
        // A fighter who already left the room can still be in the match's settlement.
        if (room.Match is { } match)
            foreach (var fighter in match.Fighters) capture.Affects(fighter.Session);
        return ValueTask.FromResult<ISessionDepartureAction?>(this);
    }

    public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        if (SeatedRoom(context.Session) is null) return;
        if (await rooms.DepartAsync(context.Session, PvpDepartureReason.Disconnected, CancellationToken.None).ConfigureAwait(false)
            is not PvpRoomOutcome.Changed departure)
            return;
        context.Then(departure.SettlementDue is { } match
            ? new Settle(rooms, settlement, sinks, logger, departure, match)
            : new Departed(sinks, logger, departure, null));
    }

    /// <summary>The duel room this exact session holds a seat in, or null.</summary>
    private PvpRoomSnapshot? SeatedRoom(SelectedSessionIdentity session) =>
        rooms.FindSeated(session.CharacterId) is { } room && room.SeatOf(session.CharacterId) is { } seat
            && room.Seats[seat] is PvpSeat.Taken taken && taken.Session == session
            ? room : null;

    private sealed class Settle(IPvpRoomDomainService rooms, IPvpSettlementDomainService settlement, IEnumerable<IPvpRoomDepartureSink> sinks, ILogger logger,
        PvpRoomOutcome.Changed departure, PvpMatchId match) : ISessionDepartureAction
    {
        public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            var settled = await settlement.SettleAsync(match, CancellationToken.None).ConfigureAwait(false);
            context.Then(new Departed(sinks, logger, departure, settled));
        }

        public IReadOnlyCollection<SelectedSessionIdentity> SettlementSessions { get; } =
            [.. (departure.Concluded?.Fighters ?? departure.After?.Match?.Fighters ?? departure.Before?.Match?.Fighters
                ?? throw new InvalidOperationException("A departure settlement requires the sampled match."))
                .Select(fighter => fighter.Session)];

        public void Quarantine() => rooms.DeferUncertainDepartureSettlement(match);

        public bool Failed(Exception error, ISessionDepartureContext context)
        {
            context.Then(new Departed(sinks, logger, departure, null));
            if (error is OperationCanceledException || TransactionOutcomeUncertainException.Contains(error))
                // Whether it committed is unknown: the departure goes out as unsettled, and the failure stands.
                return true;
            logger.LogWarning(error,
                "Duel battle {Match} could not be settled when character {Character} left; the deadline scheduler retries it",
                match.Value, context.Session.CharacterId.Value);
            return false;
        }
    }

    private sealed class Departed(IEnumerable<IPvpRoomDepartureSink> sinks, ILogger logger, PvpRoomOutcome.Changed departure,
        PvpSettlementOutcome? settled) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) =>
            SessionDepartureSinks.EachAsync(sinks, sink => sink.DepartedAsync(departure, settled, CancellationToken.None),
                (sink, error) => logger.LogError(error, "Duel departure sink {Sink} failed for character {Character}",
                    sink.GetType().Name, context.Session.CharacterId.Value));
    }
}
