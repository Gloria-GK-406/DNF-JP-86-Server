using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Sessions.Lifecycle;

namespace Dfo.Server.Application.World.BossTower;

/// <summary>The leaver leaves its boss tower run as disconnected; a departure that changed the run reaches the sinks.</summary>
/// <remarks>As for the illusion tower: exact membership, the members left behind in the footprint, sinks after commit.</remarks>
internal sealed class BossTowerDepartureParticipant(IBossTowerDomainService tower, IEnumerable<IBossTowerDepartureSink> sinks)
    : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.BossTower;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        if (tower.Find(capture.Session) is not { } run) return ValueTask.FromResult<ISessionDepartureAction?>(null);
        foreach (var member in run.Members) capture.Affects(member.Session);
        return ValueTask.FromResult<ISessionDepartureAction?>(this);
    }

    public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        if (tower.Find(context.Session) is not { } run) return;
        var departure = await tower.LeaveAsync(new TowerActionContext(context.Session, run.RunId, run.Room.Version),
            true, context.Footprint, CancellationToken.None).ConfigureAwait(false);
        if (departure.Changed) context.Then(new Departed(sinks, departure));
    }

    private sealed class Departed(IEnumerable<IBossTowerDepartureSink> sinks, BossTowerActionResult departure) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) =>
            SessionDepartureSinks.EachAsync(sinks, sink => sink.DepartedAsync(departure, CancellationToken.None));
    }
}
