using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Marriage;

namespace Dfo.Server.Application.Marriage;

internal sealed partial class MarriageDomainService
{
    public async ValueTask<CharacterId?> CloseForCharacterDeletionAsync(AccountId account, CharacterId character, CancellationToken ct)
    {
        var relation = await ledger.ForParticipantAsync(account, character, ct).ConfigureAwait(false);
        if (relation is null) return null;

        if (relation.Stage == MarriageStage.Proposed
            && await ledger.FindProposalAsync(character, ct).ConfigureAwait(false) is { State: MarriageProposalState.Pending } proposal
            && !await ledger.TransitionProposalAsync(proposal, MarriageProposalState.Expired, 2, ct).ConfigureAwait(false))
            throw new InvalidOperationException($"Could not expire marriage proposal {proposal.Id} during character deletion.");

        if (relation.Stage == MarriageStage.Preparing)
        {
            if (relation.CeremonyId is not { } ceremony
                || await AdvanceAsync(ceremony, (relation, character), ct).ConfigureAwait(false) is null)
                throw new InvalidOperationException($"Could not cancel preparing marriage {relation.Id} during character deletion.");
        }
        else
        {
            if (relation.Stage is MarriageStage.Engaged or MarriageStage.Requested
                && await reservations.ActiveAsync(relation.Id, ct).ConfigureAwait(false) is { } reservation
                && !await reservations.TransitionAsync(reservation, MarriageCeremonyState.Expired, 2, ct).ConfigureAwait(false))
                throw new InvalidOperationException($"Could not expire marriage reservation {reservation.Id} during character deletion.");

            await ledger.MustCommitAsync(relation, MarriageTrigger.ParticipantDeleted, null, null, ct).ConfigureAwait(false);
        }

        if (relation.Stage == MarriageStage.Married)
            await divorce.ClearInvitationAsync(relation.Id, ct).ConfigureAwait(false);
        var partner = PartnerOf(relation, character);
        await quests.RetireAsync(relation.Id, partner, ct).ConfigureAwait(false);
        return partner.CharacterId;
    }
}
