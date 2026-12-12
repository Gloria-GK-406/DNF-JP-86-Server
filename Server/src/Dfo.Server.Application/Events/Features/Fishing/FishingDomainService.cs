using System.Security.Cryptography;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FishingDomainService(FishingRuleService rules, IEventManagementDomainService events,
    IEventPersistence configurations, IFishingPersistence days, IDailyResetRuleService reset,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterDomainService characters,
    ICharacterBusinessInventoryDomainService inventory, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery, ICharacterActivityAdmission admission,
    ISelectedSessionDomainService sessions) : IFishingDomainService
{
    private readonly Guid instanceId = Guid.NewGuid();

    public async ValueTask<ItemDeliveryReceipt?> GrantStarterAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || !await MeetsLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await SeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return null;
        var day = reset.PeriodDay(now);
        var state = await days.GetAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var next = Sample(state, session, season.Revision, now);
        if (state.StarterGranted)
        {
            if (next != state) await days.SaveAsync(session.AccountId, season.SeasonId, day, next, ct).ConfigureAwait(false);
            return null;
        }

        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            FishingRuleService.StarterBait(), "每日钓鱼鱼饵", ct, mailOverflow: true,
            new(MailDeliveryKey: $"fishing-starter:{season.SeasonId}:{session.AccountId.Value}:{day.DayNumber}")).ConfigureAwait(false);
        await days.SaveAsync(session.AccountId, season.SeasonId, day, next with { StarterGranted = true }, ct).ConfigureAwait(false);
        return reward;
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!FishingRuleService.IsFishingShop(npcId, shopId))
            return true;
        if (!FishingRuleService.IsFishingMerchant(npcId, shopId))
            return false;
        return FishingRuleService.IsPondArea(runtime.StandingOf(session)?.Area)
            && await SeasonAsync(now, ct).ConfigureAwait(false) is not null
            && await MeetsLevelAsync(session, ct).ConfigureAwait(false);
    }

    public async ValueTask<FishingBaitView?> ReadBaitAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (await SeasonAsync(now, ct).ConfigureAwait(false) is not { } season
            || !await MeetsLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        var state = await days.GetAsync(session.AccountId, season.SeasonId, reset.PeriodDay(now), ct).ConfigureAwait(false);
        return FishingRuleService.ProjectBait(Sample(state, session, season.Revision, now));
    }

    public async ValueTask<bool> SampleOnlineAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)
            || !await MeetsLevelAsync(session, ct).ConfigureAwait(false))
            return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(session) || await SeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return false;
        var day = reset.PeriodDay(now);
        var before = await days.GetAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var next = Sample(before, session, season.Revision, now);
        if (next == before) return false;
        await days.SaveAsync(session.AccountId, season.SeasonId, day, next, ct).ConfigureAwait(false);
        return before.SampleSession is null || FishingRuleService.ProjectBait(next).Ready != FishingRuleService.ProjectBait(before).Ready;
    }

    public async ValueTask<(FishingBaitView? View, ItemDeliveryReceipt? Reward)> ClaimBaitAsync(
        SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)
            || !await MeetsLevelAsync(session, ct).ConfigureAwait(false))
            return (null, null);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await SeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return (null, null);

        var day = reset.PeriodDay(now);
        var before = await days.GetAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var state = Sample(before, session, season.Revision, now);
        if (FishingRuleService.PlanBaitClaim(state) is not { } claim)
            return (FishingRuleService.ProjectBait(state), null);
        var reward = await Grant(session, claim.Reward.ItemId, claim.Reward.Count, ct).ConfigureAwait(false);
        await days.SaveAsync(session.AccountId, season.SeasonId, day, claim.Next, ct).ConfigureAwait(false);
        return (FishingRuleService.ProjectBait(claim.Next), reward);
    }

    public async ValueTask<FishingPondResult?> FishAsync(SelectedSessionIdentity session, BusinessSlot slot, bool automatic,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)
            || !FishingRuleService.IsPondArea(runtime.StandingOf(session)?.Area)
            || admission.Conflict(ActivityAdmission.Fishing, session) is not null
            || !FishingRuleService.IsPondBaitSlot(slot) || !await MeetsLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await SeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return null;
        var day = reset.PeriodDay(now);
        var state = await days.GetAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        // The client emits this request when its animation ends; there is no independent cast request.
        if (!rules.CanSettlePond(state, now))
            return null;
        var container = inventory.GetStore(session.CharacterId, BusinessInventoryOwnership.StoreOf(slot.Space))
            .FindContainer(slot.Space);
        var bait = container is null ? null : await container.GetAsync(slot.Index, ct).ConfigureAwait(false);
        if (bait is null) return null;
        var grants = await rules.PreparePondRewardsAsync(bait.Snapshot, now, RandomNumberGenerator.GetInt32(int.MaxValue), ct)
            .ConfigureAwait(false);
        if (grants.IsEmpty) return null;
        var debit = await materials.ConsumeAsync(session, [new(slot, bait.ItemId, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return null;
        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            grants, "钓鱼", ct,
            mailOverflow: false, ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        await days.SaveAsync(session.AccountId, season.SeasonId, day, state with { LastCatch = now }, ct).ConfigureAwait(false);
        var remaining = await inventory.FindCarriedItemsAsync(session.CharacterId, bait.ItemId, ct).ConfigureAwait(false) ?? [];
        var baitSlots = remaining.Where(item => item.BusinessSlot.HasValue)
            .Select(item => new FishingBaitSlot(item.BusinessSlot!.Value, item.Snapshot.ToCore())).ToArray();
        return new(bait.ItemId, debit.Debits.Single(), reward, baitSlots);
    }

    private async ValueTask<EventConfiguration?> SeasonAsync(DateTimeOffset at, CancellationToken ct) =>
        await events.IsOpenAsync<FishingEvent>(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(FishingEvent.Definition.EventId, ct).ConfigureAwait(false)
            : null;

    private async ValueTask<bool> MeetsLevelAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is { } character
        && rules.MeetsLevel(character.Level);

    private FishingDay Sample(FishingDay state, SelectedSessionIdentity session, long revision, DateTimeOffset now) =>
        FishingRuleService.SampleOnline(state,
            $"{instanceId:N}:{revision}:{session.ConnectionId.Value}:{session.ConnectionGeneration}", now);

    private ValueTask<ItemDeliveryReceipt> Grant(SelectedSessionIdentity session, int item, int count, CancellationToken ct) =>
        delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId, [new(item, count)], "钓鱼", ct,
            mailOverflow: false, ItemDeliveryOptions.FullInventory);
}
