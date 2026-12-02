using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.PvpTotalMatchTeam;

/// <summary>Completes a pending total-match representative switch, which decides whether the roster is refreshed.</summary>
/// <remarks>
/// RETURN_SELECT_CHARACTER already sent the roster that started this automatic selection. While the A21
/// representative index is still pending, another roster restarts selection, so a duel-channel selection that
/// completes the switch with no session selected leaves the roster out. The pending switch is consumed by every
/// selection on the connection, whatever it decides.
/// </remarks>
internal sealed class RepresentativeSwitchEntryParticipant(
    IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch, ISelectedSessionDomainService sessions)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.RosterRefreshVeto;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (representativeSwitch.Consume(context.Connection, context.Account, context.RosterIndex)
            && context.Channel.IsPvp && sessions.Find(context.Account) is null)
            context.SkipRosterRefresh();
        return ValueTask.CompletedTask;
    }
}
