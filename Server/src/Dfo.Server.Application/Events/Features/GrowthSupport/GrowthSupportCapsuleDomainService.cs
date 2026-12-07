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

internal sealed record GrowthSupportCapsuleOptions(bool Enabled);

internal sealed class GrowthSupportCapsuleDomainService(GrowthSupportCapsuleOptions options,
    IEventManagementDomainService events, ITownAreaDomainService town, ICharacterDomainService characters,
    ICharacterConditionTable conditions, ICharacterActivityQuery activities, IExperienceRuleService experience,
    ICharacterBusinessInventoryDomainService inventory, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery) : IGrowthSupportCapsuleDomainService
{
    private const int Shard = 490000631;
    private const int WishCost = 2;
    private const int WishBox = 490000630;
    private const int LevelUpPercent = 90;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId,
        DateTimeOffset now, CancellationToken ct) => npcId != GrowthSupportEvent.Guide.Position.NpcId
        || await IsAtOpenNpcAsync(session, now, ct).ConfigureAwait(false)
        && await EligibleProgressAsync(session.CharacterId, ct).ConfigureAwait(false) is not null;

    public async ValueTask<GrowthCapsuleWishResult> WishAsync(SelectedSessionIdentity session, int materialIndex,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!await IsAtOpenNpcAsync(session, now, ct).ConfigureAwait(false))
            return new(GrowthCapsuleWishOutcome.Unavailable);
        if (await EligibleProgressAsync(session.CharacterId, ct).ConfigureAwait(false) is not { } progress)
            return new(GrowthCapsuleWishOutcome.Ineligible);

        var items = await inventory.FindCarriedItemsAsync(session.CharacterId, Shard, ct).ConfigureAwait(false);
        var item = items?.FirstOrDefault(item => item.Count >= WishCost && !item.Snapshot.Lifetime.IsExpired(now)
            && item.BusinessSlot is { } slot && A21InventoryLayout.ToGameSlot(slot).Index == materialIndex);
        if (item?.BusinessSlot is not { } from)
            return new(GrowthCapsuleWishOutcome.InsufficientShards);
        var debit = await materials.ConsumeAsync(session, [new(from, Shard, WishCost)], ct).ConfigureAwait(false);
        if (!debit.Success)
            return new(GrowthCapsuleWishOutcome.InsufficientShards);

        var scale = experience.CharacterScale();
        var floor = scale.ExperienceForLevel(progress.Level);
        var next = scale.ExperienceForLevel(checked((byte)(progress.Level + 1)));
        if (((long)progress.Experience - floor) * 100 >= (long)(next - floor) * LevelUpPercent)
        {
            var character = characters.Get(session.CharacterId);
            var award = await character.AddExpAsync(new(Base: checked(next - progress.Experience)), progress, ct)
                .ConfigureAwait(false);
            var points = await character.RemainingSkillPointsAsync(ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Growth capsule level-up skill state is unavailable.");
            return new(GrowthCapsuleWishOutcome.LevelUp, debit.Debits.Single(), Experience: award, SkillPoints: points);
        }

        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [new(WishBox, 1)], "胶囊爸爸的许愿奖励", ct).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != 1)
            throw new InvalidOperationException("The growth capsule wish was not delivered in full.");
        return new(GrowthCapsuleWishOutcome.BoxMailed, debit.Debits.Single(), BoxItemId: WishBox);
    }

    private async ValueTask<bool> IsAtOpenNpcAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct) =>
        options.Enabled && town.Find(session.CharacterId) is { } member && member.Session == session
        && member.Area.TownId == GrowthSupportEvent.Guide.TownId && member.Area.AreaId == GrowthSupportEvent.Guide.AreaId
        && (activities.Of(session) & (CharacterActivity.TradeAccepted | CharacterActivity.PrivateStall
            | CharacterActivity.ExpertStoreOfSession)) == 0
        && await events.IsOpenAsync<GrowthSupportEvent>(now, ct).ConfigureAwait(false);

    private async ValueTask<CharacterProgressionState?> EligibleProgressAsync(CharacterId character, CancellationToken ct) =>
        await characters.Get(character).ProgressAsync(ct).ConfigureAwait(false) is { Level: >= 50 and <= 79 } progress
        && await conditions.FindAsync(character, ct).ConfigureAwait(false) is { HardcoreMode: 0 } ? progress : null;
}
