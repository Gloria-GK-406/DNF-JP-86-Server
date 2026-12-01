using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Pvp;

/// <summary>A leaving session's pending street assault invitation is withdrawn, and both sides are told in the departure.</summary>
/// <remarks>
/// Only while the invitation probe is on: with it off no invitation is ever pending. The withdrawal is staged in the
/// step's transaction like every change to the invitations, so the notice is handed over only with it.
/// </remarks>
internal sealed class StreetAssaultInvitationDepartureParticipant(IStreetAssaultInvitationDomainService invitations)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralDurable;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(
            invitations.Enabled && invitations.Find(capture.Session) is { } invitation
                ? new Withdraw(invitations, capture.Session, invitation)
                : null);

    private sealed class Withdraw(IStreetAssaultInvitationDomainService invitations, SelectedSessionIdentity session,
        StreetAssaultInvitation invitation) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (invitations.Find(session) != invitation) return ValueTask.CompletedTask;
            invitations.Close(invitation);
            context.Notify(new StreetAssaultInvitationDepartureNotice(invitation));
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>A leaving session's street assault ends; the fighter left behind goes back to town and is told.</summary>
/// <remarks>
/// Only while the battle probe is on. The end is staged in the step's transaction and its town return runs when that
/// commits, as for every other end of a battle. The leaver itself is not returned: it is still in the world until the
/// departure ends, and would otherwise be stood in a town area and announced there on its way out.
/// </remarks>
internal sealed class StreetAssaultBattleDepartureParticipant(IStreetAssaultBattleDomainService battles)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralDurable;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        if (!battles.Enabled || battles.Find(capture.Session) is not { } battle)
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        // The opponent is sent back to town by this departure.
        foreach (var fighter in battle.Sessions) capture.Affects(fighter);
        return ValueTask.FromResult<ISessionDepartureAction?>(new End(battles));
    }

    private sealed class End(IStreetAssaultBattleDomainService battles) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (battles.Depart(context.Session) is { } finish)
                context.Notify(new StreetAssaultBattleDepartureNotice(finish));
            return ValueTask.CompletedTask;
        }
    }
}
