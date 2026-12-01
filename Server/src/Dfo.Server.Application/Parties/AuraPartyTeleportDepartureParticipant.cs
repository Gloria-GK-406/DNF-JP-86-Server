using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Parties;

/// <summary>An aura party teleport waiting on a leaving session's town visit is cancelled, and the party is told.</summary>
/// <remarks>
/// <para>
/// An invitation is bound to the members' town visits, and the leaving session's visit is the one it stands on now;
/// a member already out of town had its invitation ended by that move, which the expiry task cancels.
/// </para>
/// <para>
/// The invitation is sampled before the party slot changes the party, since that change alone would leave it for the
/// expiry task to find invalid; it is cancelled only if it is still the party's pending one, so a later invitation is
/// left alone.
/// </para>
/// </remarks>
internal sealed class AuraPartyTeleportDepartureParticipant(IAuraPartyTeleportDomainService aura, ITownAreaDomainService towns)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(
            towns.Find(capture.Session.CharacterId) is { } standing && standing.Session == capture.Session
            && aura.Find(standing.CharacterId, standing.VisitId) is { } invitation
                ? new Cancel(aura, invitation)
                : null);

    private sealed class Cancel(IAuraPartyTeleportDomainService aura, AuraPartyTeleportInvitation invitation) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (aura.Cancel(invitation)) context.Notify(new AuraPartyTeleportDepartureNotice(invitation));
            return ValueTask.CompletedTask;
        }
    }
}
