using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class GrowthCapsuleClaimDomainService(IAccountTable accounts, ICharacterDomainService characters,
    IExperienceRuleService experienceRules, IItemDeliveryDomainService delivery, IDomainTransactionAccessor transactions,
    ITownAreaDomainService towns)
    : IGrowthCapsuleClaimDomainService
{
    public async ValueTask<GrowthCapsuleClaimResult> ClaimAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (transactions.Current is null) throw new InvalidOperationException("Capsule mutations require a domain transaction.");
        if (towns.Find(session.CharacterId) is null)
            return new(null, GrowthCapsuleClaimFailure.NotInTown);
        if (await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } progress
            || !experienceRules.CanUseGrowthCapsule(progress.Level))
            return new(null, GrowthCapsuleClaimFailure.Unavailable);

        var policy = experienceRules.Progression();
        var state = await accounts.FindExperienceAsync(session.AccountId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Experience capsule account is unavailable.");
        if (state.GrowthCapsuleExperience < policy.GrowthCapsuleMaximum)
            return new(null, GrowthCapsuleClaimFailure.InsufficientExperience);
        if (policy.GrowthCapsuleRewardItemId <= 0 || policy.GrowthCapsuleRewardCount <= 0)
            return new(null, GrowthCapsuleClaimFailure.Unavailable);

        var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [new(policy.GrowthCapsuleRewardItemId, policy.GrowthCapsuleRewardCount)],
            "成長カプセル", ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        if (await accounts.SetExperienceAsync(session.AccountId, state.HonourExperience,
            state.GrowthCapsuleExperience - policy.GrowthCapsuleMaximum, ct).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Experience capsule account refused the claim.");
        return new(new(policy.GrowthCapsuleRewardItemId, policy.GrowthCapsuleRewardCount, receipt), null);
    }
}
