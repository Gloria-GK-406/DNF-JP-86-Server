using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportCapsuleDomainService(ManagedEventDeploymentSwitches switches,
    IEventManagementDomainService events, ITownAreaDomainService town, ICharacterDomainService characters,
    ICharacterConditionTable conditions, ICharacterActivityQuery activities, GrowthSupportCapsuleRuleService rules,
    ICharacterBusinessInventoryDomainService inventory, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery) : IGrowthSupportCapsuleDomainService
{
    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId,
        DateTimeOffset now, CancellationToken ct) => !rules.IsGuide(npcId)
        || await IsAtOpenNpcAsync(session, now, ct).ConfigureAwait(false)
        && await EligibleProgressAsync(session.CharacterId, ct).ConfigureAwait(false) is not null;

    public async ValueTask<GrowthCapsuleWishResult> WishAsync(SelectedSessionIdentity session, BusinessSlot? materialSlot,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!await IsAtOpenNpcAsync(session, now, ct).ConfigureAwait(false))
            return new(GrowthCapsuleWishOutcome.Unavailable);
        if (await EligibleProgressAsync(session.CharacterId, ct).ConfigureAwait(false) is not { } progress)
            return new(GrowthCapsuleWishOutcome.Ineligible);

        if (materialSlot is not { } from)
            return new(GrowthCapsuleWishOutcome.InsufficientShards);

        var cost = rules.WishCost(from);
        var items = await inventory.FindCarriedItemsAsync(session.CharacterId, cost.ItemId, ct).ConfigureAwait(false);
        if (items?.Any(item => item.BusinessSlot == from && item.Count >= cost.Count
            && !item.Snapshot.Lifetime.IsExpired(now)) != true)
            return new(GrowthCapsuleWishOutcome.InsufficientShards);

        var debit = await materials.ConsumeAsync(session, [cost], ct).ConfigureAwait(false);
        if (!debit.Success)
            return new(GrowthCapsuleWishOutcome.InsufficientShards);

        if (rules.LevelUpReward(progress) is { } levelUp)
        {
            var character = characters.Get(session.CharacterId);
            var award = await character.AddExpAsync(levelUp, progress, ct).ConfigureAwait(false);
            var points = await character.RemainingSkillPointsAsync(ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Growth capsule level-up skill state is unavailable.");
            return new(GrowthCapsuleWishOutcome.LevelUp, debit.Debits.Single(), Experience: award, SkillPoints: points);
        }

        var box = rules.BoxReward;
        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [box], "胶囊爸爸的许愿奖励", ct).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != box.Count)
            throw new InvalidOperationException("The growth capsule wish was not delivered in full.");
        return new(GrowthCapsuleWishOutcome.BoxMailed, debit.Debits.Single(), BoxItemId: box.ItemId);
    }

    private async ValueTask<bool> IsAtOpenNpcAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct) =>
        switches.IsEnabled(GrowthSupportEvent.Definition, ManagedEventSurface.TownNpc) && town.Find(session.CharacterId) is { } member && member.Session == session
        && rules.CanUseGuide(member.Area.TownId, member.Area.AreaId, activities.Of(session))
        && await events.IsOpenAsync<GrowthSupportEvent>(now, ct).ConfigureAwait(false);

    private async ValueTask<CharacterProgressionState?> EligibleProgressAsync(CharacterId character, CancellationToken ct) =>
        await characters.Get(character).ProgressAsync(ct).ConfigureAwait(false) is { } progress
        && rules.IsEligible(progress, (await conditions.FindAsync(character, ct).ConfigureAwait(false))?.HardcoreMode)
            ? progress : null;
}
