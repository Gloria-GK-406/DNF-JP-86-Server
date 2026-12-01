using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Application.Sessions;

/// <summary>The leaver's exact readiness in the duelling lobby is cleared, before its duel room seat is left.</summary>
internal sealed class PvpLobbyDepartureParticipant(IPvpLobbyDomainService lobby) : ISessionDepartureParticipant, ISessionDepartureAction
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.PvpLobby;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(this);

    public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
    {
        _ = lobby.ClearReadyExact(context.Session);
        return ValueTask.CompletedTask;
    }
}
