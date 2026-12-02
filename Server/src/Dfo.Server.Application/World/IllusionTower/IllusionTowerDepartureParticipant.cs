using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Sessions.Lifecycle;

namespace Dfo.Server.Application.World.IllusionTower;

/// <summary>The leaver leaves its illusion tower run as disconnected; a departure that changed the run reaches the sinks.</summary>
/// <remarks>
/// Tower membership belongs to the exact selected-session generation, so it is released even after that generation
/// lost the selection to another. The departure settles the members it leaves behind, so they are inside its
/// footprint. The sinks hear of it only once it has committed, in a step of their own.
/// </remarks>
internal sealed class IllusionTowerDepartureParticipant(
    IIllusionTowerDomainService tower, IEnumerable<IIllusionTowerDepartureSink> sinks)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.IllusionTower;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        if (tower.Find(capture.Session) is not { } run) return ValueTask.FromResult<ISessionDepartureAction?>(null);
        foreach (var member in run.Members) capture.Affects(member.Session);
        return ValueTask.FromResult<ISessionDepartureAction?>(new Leave(tower, sinks, run));
    }

    private sealed class Leave(IIllusionTowerDomainService tower, IEnumerable<IIllusionTowerDepartureSink> sinks,
        IllusionTowerSnapshot run) : ISessionDepartureAction
    {
        public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            var departure = await tower.LeaveAsync(new TowerActionContext(context.Session, run.RunId, run.Room.Version),
                true, context.Footprint, CancellationToken.None).ConfigureAwait(false);
            if (departure.Changed) context.Then(new Departed(sinks, departure));
        }

        public void Quarantine() => tower.QuarantineDeparture(run);
    }

    private sealed class Departed(IEnumerable<IIllusionTowerDepartureSink> sinks, TowerActionResult departure) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) =>
            SessionDepartureSinks.EachAsync(sinks, sink => sink.DepartedAsync(departure, CancellationToken.None));
    }
}
