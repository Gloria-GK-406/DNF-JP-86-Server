using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Application.Raids;

/// <summary>The raid releases the leaver's exact lease, before its dungeon run ends.</summary>
/// <remarks>Asked of every departure: the raid knows whether this exact generation holds a lease.</remarks>
internal sealed class AntonRaidLeaseDepartureParticipant(IAntonRaidDomainService raids)
    : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.RaidLease;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        if (raids.Disconnected(context.Session) is { } change)
            context.Notify(new AntonRaidDepartureNotice(change));
        return ValueTask.CompletedTask;
    }
}
