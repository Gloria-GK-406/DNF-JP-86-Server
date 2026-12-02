using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Pvp;

/// <remarks>
/// <para>
/// Asks the admission through the duel seat and trade readers alone: the full activity set reads pending invitations
/// back from here (spec-005 RQ-008).
/// </para>
/// <para>
/// Both sides are busy with a pending invitation for as long as it is held here, usable or not: an invitation shows
/// only once its transaction commits and goes when that of its close commits or when the sweep removes it, so each
/// writes the activity store at once at that point.
/// </para>
/// </remarks>
internal sealed class StreetAssaultInvitationDomainService(StreetAssaultProbes probes, TimeProvider clock, StreetAssaultRuleService rules,
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, IPartyService parties,
    CharacterActivityReading activityReading, DuelSeatActivityReader duelSeatActivity, TradeActivityReader tradeActivity,
    ICharacterRelationQueryDomainService relations, IDomainTransactionAccessor transactions, CharacterActivityStore activities)
    : IStreetAssaultInvitationDomainService
{
    private readonly Dictionary<SelectedSessionIdentity, PendingInvitation> active = [];

    public bool Enabled => probes.Invitations;

    public async ValueTask<bool> InviteAsync(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee,
        CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(StreetAssaultInvitationDomainService) + "." + nameof(InviteAsync));
        // A pending invitation on either side is this owner's own occupancy (spec-005 class c).
        if (!Enabled || inviter.AccountId == invitee.AccountId || active.ContainsKey(inviter) || active.ContainsKey(invitee)
            || !CanInviteInTown(inviter, invitee) || await IsBlockedAsync(inviter, invitee, ct).ConfigureAwait(false))
            return false;

        // Re-read after the store query, since connections can be revoked while the command is waiting.
        var from = EligibleTownMember(inviter);
        var to = EligibleTownMember(invitee);
        if (from is null || to is null || from.Area != to.Area) return false;

        var invitation = new StreetAssaultInvitation(inviter, invitee);
        var pending = new PendingInvitation(invitation, from.VisitId, to.VisitId, clock.GetUtcNow() + rules.InvitationLifetime);
        Stage(() =>
        {
            active.Add(inviter, pending);
            active.Add(invitee, pending);
            Track(invitation);
        });
        return true;
    }

    public StreetAssaultInvitation? FindResponse(SelectedSessionIdentity invitee, ushort inviterWireUserId) =>
        active.TryGetValue(invitee, out var pending) && pending.Invitation.Invitee == invitee
            && pending.Invitation.Inviter.WireUserId == inviterWireUserId ? pending.Invitation : null;

    public StreetAssaultInvitation? Find(SelectedSessionIdentity session) => active.GetValueOrDefault(session)?.Invitation;

    public async ValueTask<bool> CanAcceptAsync(StreetAssaultInvitation invitation, CancellationToken ct) =>
        active.TryGetValue(invitation.Inviter, out var pending) && ReferenceEquals(pending.Invitation, invitation)
        && IsUsable(pending) && !await IsBlockedAsync(invitation.Inviter, invitation.Invitee, ct).ConfigureAwait(false)
        && IsUsable(pending);

    public void Close(StreetAssaultInvitation invitation)
    {
        GameplayWriteAssertion.Writing(nameof(StreetAssaultInvitationDomainService) + "." + nameof(Close));
        if (active.TryGetValue(invitation.Inviter, out var pending) && ReferenceEquals(pending.Invitation, invitation))
            Stage(() => Remove(invitation));
    }

    public IReadOnlyList<StreetAssaultInvitation> RemoveInvalid()
    {
        GameplayWriteAssertion.Writing(nameof(StreetAssaultInvitationDomainService) + "." + nameof(RemoveInvalid));
        var invalid = active.Values.Distinct().Where(pending => !IsUsable(pending))
            .Select(pending => pending.Invitation).ToArray();
        foreach (var invitation in invalid) Remove(invitation);
        return invalid;
    }

    private void Remove(StreetAssaultInvitation invitation)
    {
        active.Remove(invitation.Inviter);
        active.Remove(invitation.Invitee);
        Track(invitation);
    }

    /// <summary>Writes whether each side of <paramref name="invitation"/> now finds a pending invitation.</summary>
    private void Track(StreetAssaultInvitation invitation)
    {
        foreach (var side in (ReadOnlySpan<SelectedSessionIdentity>)[invitation.Inviter, invitation.Invitee])
        {
            if (active.ContainsKey(side)) activities.Hold(CharacterActivity.StreetAssaultInvitation, side, ActivityWrite.Immediate);
            else activities.Drop(CharacterActivity.StreetAssaultInvitation, side, ActivityWrite.Immediate);
        }
    }

    private bool CanInviteInTown(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee) =>
        EligibleTownMember(inviter) is { } from && EligibleTownMember(invitee) is { } to && from.Area == to.Area;

    private bool IsUsable(PendingInvitation pending) => pending.Deadline > clock.GetUtcNow()
        && EligibleTownMember(pending.Invitation.Inviter)?.VisitId == pending.InviterVisitId
        && EligibleTownMember(pending.Invitation.Invitee)?.VisitId == pending.InviteeVisitId;

    // Inviting, accepting and the sweep that closes an invitation no longer usable all ask this, for either side.
    private TownAreaMember? EligibleTownMember(SelectedSessionIdentity session) =>
        sessions.IsInWorld(session)
        && towns.Find(session.CharacterId) is { SharesTownPresence: true, Area.Instance: 0, VisitId: > 0 } member
        && member.Session == session && parties.KeyOf(session.CharacterId).Kind != PartyKeyKind.Real
        && activityReading.Conflict(ActivityAdmission.StreetAssaultInvitation, session, duelSeatActivity, tradeActivity) is null
            ? member : null;

    private async ValueTask<bool> IsBlockedAsync(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee,
        CancellationToken ct) =>
        await relations.ExistsAsync(inviter.CharacterId, invitee.CharacterId, CharacterRelationKind.Blacklist, ct).ConfigureAwait(false)
        || await relations.ExistsAsync(invitee.CharacterId, inviter.CharacterId, CharacterRelationKind.Blacklist, ct).ConfigureAwait(false);

    private void Stage(Action apply)
    {
        var transaction = transactions.Current is { IsReadOnly: false } current ? current
            : throw new InvalidOperationException("Street assault invitations require a writable transaction.");
        transaction.Enlist(this, () => new Changes()).Actions.Add(apply);
    }

    private sealed record PendingInvitation(StreetAssaultInvitation Invitation, long InviterVisitId, long InviteeVisitId,
        DateTimeOffset Deadline);

    private sealed class Changes : ITransactionParticipant
    {
        internal List<Action> Actions { get; } = [];
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            foreach (var apply in Actions) apply();
            return ValueTask.CompletedTask;
        }
        public ValueTask RollbackAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
