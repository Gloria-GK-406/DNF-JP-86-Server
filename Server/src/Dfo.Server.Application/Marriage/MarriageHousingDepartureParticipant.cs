using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Application.Marriage;

/// <summary>The marriage housing the exact leaving session had open closes with it.</summary>
internal sealed class MarriageHousingDepartureParticipant(IMarriageHousingSessionDomainService housing)
    : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.MarriageHousing;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        housing.CloseExact(context.Session);
        return ValueTask.CompletedTask;
    }
}
