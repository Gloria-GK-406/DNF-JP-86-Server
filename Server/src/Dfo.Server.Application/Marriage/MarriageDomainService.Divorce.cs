using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Marriage;

internal sealed partial class MarriageDomainService
{
    public async ValueTask<MarriageDivorceResult> ForceAsync(SelectedSessionIdentity actor, CancellationToken ct)
    {
        if (!eligibility.IsCurrent(actor) || !await eligibility.AtWeddingPriestAsync(actor, ct).ConfigureAwait(false)
            || await ledger.ForSessionAsync(actor, ct).ConfigureAwait(false) is not { Stage: MarriageStage.Married } relation)
            return new(MarriageDivorceStatus.Unavailable);

        var result = await CloseForDivorceAsync(relation, actor, forced: true, ct).ConfigureAwait(false);
        if (result.Status == MarriageDivorceStatus.Succeeded)
            await divorce.ClearInvitationAsync(relation.Id, ct).ConfigureAwait(false);
        return result;
    }

    public async ValueTask<MarriageDivorceStatus> InviteAsync(SelectedSessionIdentity applicant, SelectedSessionIdentity recipient,
        CancellationToken ct)
    {
        if (!await CanAgreeAsync(applicant, recipient, ct).ConfigureAwait(false)
            || await ledger.ForPairAsync(applicant, recipient, ct).ConfigureAwait(false) is not { Stage: MarriageStage.Married } relation)
            return MarriageDivorceStatus.Unavailable;

        return await divorce.TryInviteAsync(relation.Id, applicant, recipient, ct).ConfigureAwait(false)
            ? MarriageDivorceStatus.Succeeded : MarriageDivorceStatus.Unavailable;
    }

    public async ValueTask<MarriageDivorceInvitation?> ReceivedAsync(SelectedSessionIdentity actor, CancellationToken ct) =>
        await ledger.ForSessionAsync(actor, ct).ConfigureAwait(false) is { Stage: MarriageStage.Married } relation
        ? await divorce.ReceivedAsync(relation.Id, actor, ct).ConfigureAwait(false) : null;

    public async ValueTask<MarriageDivorceResult> RespondAsync(MarriageDivorceInvitation expected, byte outcome, CancellationToken ct)
    {
        if (outcome > 2 || !eligibility.IsCurrent(expected.Recipient)
            || !await divorce.TakeInvitationAsync(expected, ct).ConfigureAwait(false))
            return new(MarriageDivorceStatus.Unavailable);

        if (expected.ExpiresAt <= clock.GetUtcNow())
            return new(MarriageDivorceStatus.Expired, AnsweredInvitation: expected);
        if (outcome != 0) return new(MarriageDivorceStatus.Succeeded, AnsweredInvitation: expected);
        if (!await CanAgreeAsync(expected.Applicant, expected.Recipient, ct).ConfigureAwait(false)
            || await ledger.ForPairAsync(expected.Applicant, expected.Recipient, ct).ConfigureAwait(false) is not { Stage: MarriageStage.Married } relation
            || relation.Id != expected.RelationId)
            return new(MarriageDivorceStatus.Unavailable, AnsweredInvitation: expected);

        var result = await CloseForDivorceAsync(relation, expected.Applicant, forced: false, ct).ConfigureAwait(false);
        return result with { AnsweredInvitation = expected };
    }

    public ValueTask<IReadOnlyList<MarriageDivorceInvitation>> ExpiredAsync(CancellationToken ct) =>
        divorce.ExpiredAsync(ct);

    public ValueTask<bool> ExpireAsync(MarriageDivorceInvitation invitation, CancellationToken ct) =>
        divorce.ExpireAsync(invitation, ct);

    private async ValueTask<bool> CanAgreeAsync(SelectedSessionIdentity applicant, SelectedSessionIdentity recipient,
        CancellationToken ct) =>
        eligibility.IsCurrent(applicant) && eligibility.IsCurrent(recipient) && eligibility.SameTown(applicant, recipient)
        && await eligibility.AtWeddingPriestAsync(applicant, ct).ConfigureAwait(false);

    private async ValueTask<MarriageDivorceResult> CloseForDivorceAsync(MarriageRelation relation, SelectedSessionIdentity payer,
        bool forced, CancellationToken ct)
    {
        var partner = PartnerOf(relation, payer.CharacterId);
        if (!await divorce.IsActiveAsync(partner, ct).ConfigureAwait(false))
            return new(MarriageDivorceStatus.Unavailable);

        int? balance = null;
        if (forced && divorce.ForcedFee is > 0 and var fee)
        {
            balance = await divorce.TryChargeAsync(payer.CharacterId, fee, ct).ConfigureAwait(false);
            if (balance is null) return new(MarriageDivorceStatus.InsufficientFunds);
        }
        await ledger.MustCommitAsync(relation, MarriageTrigger.Divorce, null, null, ct).ConfigureAwait(false);
        await quests.RetireAsync(relation.Id, payer, ct).ConfigureAwait(false);
        await quests.RetireAsync(relation.Id, partner, ct).ConfigureAwait(false);
        await divorce.RecordCooldownAsync(payer.CharacterId, partner.CharacterId, ct).ConfigureAwait(false);
        return new(MarriageDivorceStatus.Succeeded, partner.CharacterId, balance);
    }
}
