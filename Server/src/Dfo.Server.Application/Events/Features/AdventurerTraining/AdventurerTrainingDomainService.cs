using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class AdventurerTrainingDomainService(AdventurerTrainingRuleService rules,
    IEventManagementDomainService events, IEventPersistence configurations, IAdventurerTrainingPersistence progress,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterDomainService characters,
    ICharacterActivityAdmission admission, IItemDeliveryDomainService delivery, TimeProvider clock,
    ICharacterBusinessInventoryDomainService carried, IMaterialConsumptionDomainService materials,
    ISelectedSessionDomainService sessions,
    IDungeonAdmissionDomainService dungeonAdmission, IDungeonVisitDomainService visits,
    IDungeonStructureRuleService layouts, IDungeonRunQueryDomainService runs, IDailyResetRuleService days,
    IEntryPlacementRuleService entryPlacement, DungeonRunStore.AdventurerVacationService vacationRuns)
    : IAdventurerTrainingDomainService
{
    private const int CoinItemId = IAdventurerTrainingDomainService.CoinItem;
    private const int LegacyCoinItemId = IAdventurerTrainingDomainService.LegacyCoinItem;
    public async ValueTask<AdventurerTrainingState?> ReadAsync(SelectedSessionIdentity player, DateTimeOffset at,
        CancellationToken ct)
    {
        if (await TrainingSeasonAsync(at, ct).ConfigureAwait(false) is not { } season) return null;
        return await ViewAsync(player, await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false), at, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<AdventurerTrainingResult> PlayNativeAsync(SelectedSessionIdentity player,
        AdventurerTrainingInput input, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (runtime.StandingOf(player) is not { Area: var area }
            || (area.TownId != AdventurerTrainingEvent.ActivityTown && (input.Action != AdventurerTrainingAction.Restart
                || !await entryPlacement.IsSeriaRoomAsync(area.TownId, area.AreaId, ct).ConfigureAwait(false)))
            || admission.Conflict(ActivityAdmission.AdventurerTraining, player) is not null
            || await characters.Get(player.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || !rules.MeetsMinimumLevel(character.Level))
            return new(null, false, false);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return new(null, false, false);

        var state = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var before = await ViewAsync(player, state, now, ct).ConfigureAwait(false);
        if (rules.PlanAction(state, input, before.CarriedCoins) is not { } plan)
            return new(before, false, false);

        MaterialConsumptionResult? debit = null;
        if (plan.CoinCost > 0)
        {
            var coin = (await CoinStacksAsync(player, now, ct).ConfigureAwait(false)).First();
            debit = await materials.ConsumeAsync(player, [new(coin.BusinessSlot!.Value, coin.Snapshot.ItemId, plan.CoinCost)],
                ct).ConfigureAwait(false);
            if (!debit.Success) return new(before, false, false);
        }

        var receipt = plan.CoinReward > 0
            ? await delivery.GrantToInventoryAsync(player.AccountId, player.CharacterId, [new(CoinItemId, plan.CoinReward)],
                season.Title, ct, mailOverflow: true).ConfigureAwait(false)
            : null;
        return await SaveActionAsync(player, season, before.Age, plan.Next, now, ct, debit?.Debits, receipt).ConfigureAwait(false);
    }

    private async ValueTask<AdventurerTrainingResult> SaveActionAsync(SelectedSessionIdentity player, EventConfiguration season,
        byte oldAge, AdventurerTrainingProgress next, DateTimeOffset now, CancellationToken ct,
        IReadOnlyList<MaterialDebit>? debits = null, ItemDeliveryReceipt? receipt = null)
    {
        var age = AdventurerTrainingRuleService.Age(next);
        if (AdventurerTrainingRuleService.GrowthReward(oldAge, age) is { } growth)
            next = await AwardGrowthAsync(player, season, next, growth.LastMilestone, growth.Boxes, now, ct).ConfigureAwait(false);
        if (AdventurerTrainingRuleService.FinishRound(oldAge, next) is { } completion)
        {
            next = completion.Next;
            await SendCompletionAsync(player, season, next, completion.Ending, now, ct).ConfigureAwait(false);
        }

        await progress.SaveAsync(player.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        return new(await ViewAsync(player, next, now, ct).ConfigureAwait(false), true, age > oldAge, debits, receipt);
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npc, DateTimeOffset now,
        CancellationToken ct) =>
        npc != IAdventurerTrainingDomainService.ShopNpc
        || runtime.StandingOf(player) is { Area.TownId: AdventurerTrainingEvent.ActivityTown, Area.AreaId: 1 }
            && await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not null;

    public async ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.MeetsMinimumLevel(level) || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is null
            || !await rules.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return;
        var current = await ReadNativeProgressAsync(account, season, ct).ConfigureAwait(false);
        if (!rules.HasPointRoom(current)
            || !await configurations.TryRecordConsumedRunAsync(AdventurerTrainingEvent.Definition.EventId,
                season.SeasonId, account, run, ct).ConfigureAwait(false)) return;
        await progress.SaveAsync(account, season.SeasonId, current with { Points = rules.AddPoints(current.Points, 2) }, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<bool> RecordOnlineAsync(SelectedSessionIdentity player, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(player) || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is null
            || await characters.Get(player.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || !rules.MeetsMinimumLevel(character.Level))
            return false;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(player) || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return false;
        var current = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var next = rules.SampleOnline(current, $"{player.ConnectionId.Value}:{player.ConnectionGeneration}", now.ToUnixTimeSeconds());
        if (ReferenceEquals(current, next)) return false;
        await progress.SaveAsync(player.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        return next.Points > current.Points;
    }

    private async ValueTask<EventConfiguration?> TrainingSeasonAsync(DateTimeOffset at, CancellationToken ct) =>
        await events.IsOpenAsync<AdventurerTrainingEvent>(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(AdventurerTrainingEvent.Definition.EventId, ct).ConfigureAwait(false) : null;

    private async ValueTask<AdventurerTrainingProgress> ReadNativeProgressAsync(AccountId account,
        EventConfiguration season, CancellationToken ct)
    {
        return AdventurerTrainingRuleService.Normalize(
            await progress.ReadAsync(account, season.SeasonId, ct).ConfigureAwait(false));
    }

    private async ValueTask<AdventurerTrainingState> ViewAsync(SelectedSessionIdentity player,
        AdventurerTrainingProgress state, DateTimeOffset now, CancellationToken ct) =>
        new(state, AdventurerTrainingRuleService.Age(state), (await CoinStacksAsync(player, now, ct).ConfigureAwait(false)).Sum(item => item.Count));

    private async ValueTask<ItemReference[]> CoinStacksAsync(SelectedSessionIdentity player, DateTimeOffset at,
        CancellationToken ct)
    {
        var legacy = await carried.FindCarriedItemsAsync(player.CharacterId, LegacyCoinItemId, ct).ConfigureAwait(false);
        var primary = await carried.FindCarriedItemsAsync(player.CharacterId, CoinItemId, ct).ConfigureAwait(false);
        return (legacy ?? []).Concat(primary ?? [])
            .Where(item => item.BusinessSlot is { } slot && slot.Space.IsCarriedItemSpace() && item.IsPile
                && !item.Snapshot.IsMirror && item.Snapshot.EquipmentLockId == 0 && item.Snapshot.SortLockFlag == 0
                && !item.Snapshot.Lifetime.IsExpired(at)).ToArray();
    }
}
