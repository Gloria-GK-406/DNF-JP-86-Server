using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>The leaver's part of its dungeon run ends, or the whole run when nobody else is left in it.</summary>
/// <remarks>
/// <para>
/// The run is sampled before anything moves: it is reached through the party, which the party slot leaves before
/// this one runs. The run's members are its party's, so having left the party, the character's part of the run ends.
/// </para>
/// <para>
/// An Anton raid run first queues the member's departure with the raid, outside the step that ends the run: a queue
/// that fails does not keep the run from ending. Once the run has ended for the character, a step of its own hands
/// the departure to the dungeon departure trigger, with the run as it was sampled, and then completes the raid's.
/// </para>
/// </remarks>
internal sealed class DungeonRunDepartureParticipant(
    ISelectedSessionDomainService sessions,
    IDungeonRunDepartureDomainService dungeonRuns,
    IDungeonDepartureTrigger departures,
    IAntonRaidDomainService raids) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.DungeonRun;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        // Only the session still owning the selection speaks for the character's run; a stale one leaves it alone.
        if (sessions.StandingOf(session) is null || dungeonRuns.Find(session.CharacterId) is not { } run)
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        var raidRun = run.Layout.Mode is DungeonRunMode.AntonRaid ? new AntonRaidMemberDeparture(run.RunId, session) : null;
        var end = new End(dungeonRuns, new Departed(departures, raids, session, run, raidRun));
        return ValueTask.FromResult<ISessionDepartureAction?>(raidRun is null ? end : new QueueRaidDeparture(raids, raidRun, end));
    }

    private sealed class QueueRaidDeparture(IAntonRaidDomainService raids, AntonRaidMemberDeparture departure, End end)
        : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            raids.QueueMemberDeparture(departure);
            context.Then(end);
            return ValueTask.CompletedTask;
        }

        public bool Failed(Exception error, ISessionDepartureContext context)
        {
            context.Then(end);
            return true;
        }
    }

    private sealed class End(IDungeonRunDepartureDomainService dungeonRuns, Departed departed) : ISessionDepartureAction
    {
        public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (await dungeonRuns.EndAsync(departed.Session.CharacterId, departed.Run.RunId).ConfigureAwait(false))
                context.Then(departed);
        }
    }

    private sealed class Departed(IDungeonDepartureTrigger departures, IAntonRaidDomainService raids,
        SelectedSessionIdentity session, DungeonRunState run, AntonRaidMemberDeparture? raidRun) : ISessionDepartureAction
    {
        public SelectedSessionIdentity Session => session;

        public DungeonRunState Run => run;

        public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            // The departure finishes and the raid are each told whatever the other did.
            var failures = new List<Exception>();
            try
            {
                // Not cancellable: the run has already ended for the character, so its finishes are owed regardless.
                await departures.DepartAsync(
                    new(run.RunId, DungeonDepartureReason.SessionDeparture, run,
                        [new(session.CharacterId, session, Ended: true)]),
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception error) { failures.Add(error); }

            if (raidRun is not null)
            {
                try { _ = raids.CompleteMemberDeparture(raidRun); }
                catch (Exception error) { failures.Add(error); }
            }

            SessionDepartureSinks.Throw(failures);
        }
    }
}
