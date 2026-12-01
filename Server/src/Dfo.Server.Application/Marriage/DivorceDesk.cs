using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Marriage;

internal sealed class DivorceDesk(IMarriageDivorceDomainStore store, IMarriageProposalContentSource content,
    IMarriageProposalRuleService proposalRules, IDailyResetRuleService days, TimeProvider clock,
    ICharacterDomainService characters, ICharacterTable owners)
{
    // A restarted host can reuse a network connection ID and generation.
    private readonly Guid serverRunId = Guid.NewGuid();

    public int ForcedFee => content.Load().MarriedDivorceGold;

    public ValueTask<int?> TryChargeAsync(CharacterId payer, int fee, CancellationToken ct) =>
        characters.Get(payer).TrySpendGoldAsync(fee, ct);

    public async ValueTask<bool> IsActiveAsync(SelectedSessionIdentity participant, CancellationToken ct) =>
        await owners.FindOwnerAsync(participant.CharacterId, ct).ConfigureAwait(false) == participant.AccountId;

    public ValueTask RecordCooldownAsync(CharacterId first, CharacterId second, CancellationToken ct) =>
        store.RecordCooldownAsync(first, second,
            days.PeriodStart(clock.GetUtcNow()).AddDays(content.Load().DivorceCooldownDays), ct);

    public async ValueTask<bool> PermitsPairAsync(CharacterId first, CharacterId second, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return !await store.IsCoolingDownAsync(first, now, ct).ConfigureAwait(false)
            && !await store.IsCoolingDownAsync(second, now, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> TryInviteAsync(Guid relation, SelectedSessionIdentity applicant,
        SelectedSessionIdentity recipient, CancellationToken ct)
    {
        if (await store.ReadInvitationAsync(relation, ct).ConfigureAwait(false) is { } pending)
        {
            if (pending.ServerRunId == serverRunId) return false;
            _ = await store.RemoveInvitationAsync(pending, ct).ConfigureAwait(false);
        }
        await store.InsertInvitationAsync(new(Guid.NewGuid(), relation, serverRunId, applicant, recipient,
            clock.GetUtcNow() + proposalRules.Lifetime), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask ClearInvitationAsync(Guid relation, CancellationToken ct)
    {
        if (await store.ReadInvitationAsync(relation, ct).ConfigureAwait(false) is { } pending)
            _ = await store.RemoveInvitationAsync(pending, ct).ConfigureAwait(false);
    }

    public async ValueTask<MarriageDivorceInvitation?> ReceivedAsync(Guid relation, SelectedSessionIdentity actor,
        CancellationToken ct) =>
        await store.ReadInvitationAsync(relation, ct).ConfigureAwait(false) is { } invitation
        && invitation.ServerRunId == serverRunId && invitation.Recipient == actor ? invitation : null;

    public ValueTask<bool> TakeInvitationAsync(MarriageDivorceInvitation expected, CancellationToken ct) =>
        expected.ServerRunId == serverRunId ? store.RemoveInvitationAsync(expected, ct) : ValueTask.FromResult(false);

    public ValueTask<IReadOnlyList<MarriageDivorceInvitation>> ExpiredAsync(CancellationToken ct) =>
        store.ExpiredAsync(clock.GetUtcNow(), ct);

    public async ValueTask<bool> ExpireAsync(MarriageDivorceInvitation invitation, CancellationToken ct) =>
        invitation.ExpiresAt <= clock.GetUtcNow()
        && await store.RemoveInvitationAsync(invitation, ct).ConfigureAwait(false)
        && invitation.ServerRunId == serverRunId;
}
