using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Application.Creatures;

/// <summary>The leaver's creatures leave with it.</summary>
/// <remarks>Only the session still owning the selection takes them: a successor that has begun keeps its own.</remarks>
internal sealed class CreatureDepartureParticipant(ISelectedSessionDomainService sessions, ICreatureRuntimeDomainService creatures)
    : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.CreatureDeparture;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(sessions.StandingOf(capture.Session) is null ? null : this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken) =>
        creatures.LeaveAsync(context.Session, CancellationToken.None);
}
