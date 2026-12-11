using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FarmDomainService(IEventPersistence events, IEventManagementDomainService management,
    IFarmPersistence store, ITownAreaDomainService town, IEntryPlacementRuleService placement, ICharacterActivityQuery activities,
    ICharacterBusinessInventoryDomainService inventory, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery, IDailyResetRuleService days, FarmRuleService farmRules, TimeProvider clock) : IFarmDomainService
{
    private readonly Dictionary<AccountId, (SelectedSessionIdentity Session, string Season, long Revision, long At)> timerSamples = [];

    // Candidate material rate: one cotton per recommended, non-practice clear, once per account/run.
    public async ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity player,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (!FarmRuleService.IsEligibleClear(run, player)
            || !await management.IsOpenAsync<FarmEvent>(now, ct)
            || !await farmRules.IsRecommendedAsync(run.Layout.DungeonId, level, ct)) return null;
        var config = await events.ConfigurationAsync(FarmEvent.Definition.EventId, ct) ?? FarmEvent.Definition.InitialConfiguration;
        if (!await events.TryRecordConsumedRunAsync(FarmEvent.Definition.EventId, config.SeasonId, player.AccountId, run.RunId.Value, ct)) return null;
        return await delivery.GrantToInventoryAsync(player.AccountId, player.CharacterId, [FarmRuleService.ClearReward],
            config.Title, ct, mailOverflow: true);
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset now, CancellationToken ct) =>
        npcId != FarmEvent.ShopNpcId || (town.Find(player.CharacterId) is { } member && member.Session == player
            && member.Area.TownId == FarmEvent.TownId && member.Area.AreaId == 0 && await management.IsOpenAsync<FarmEvent>(now, ct));

    public async ValueTask<FarmResult> PlayAsync(SelectedSessionIdentity player, FarmMove move, CancellationToken ct)
    {
        if (town.Find(player.CharacterId) is not { } member || member.Session != player
            || (member.Area.TownId != FarmEvent.TownId && !await placement.IsSeriaRoomAsync(member.Area.TownId, member.Area.AreaId, ct)))
            return new(FarmStatus.OutsideTown);
        if (move.Action == FarmAction.Help) return new(FarmStatus.Help);
        if ((activities.Of(player) & (CharacterActivity.TradeAccepted | CharacterActivity.PrivateStall | CharacterActivity.ExpertStoreOfSession)) != 0)
            return new(FarmStatus.OutsideTown);
        var now = clock.GetUtcNow();
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (!await management.IsOpenAsync<FarmEvent>(now, ct).ConfigureAwait(false)
            || farmRules.ReadFeedSeconds() is not { } feedSeconds) return new(FarmStatus.Closed);
        var configuration = await events.ConfigurationAsync(FarmEvent.Definition.EventId, ct).ConfigureAwait(false)
            ?? FarmEvent.Definition.InitialConfiguration;
        var season = configuration.SeasonId;
        var seconds = now.ToUnixTimeSeconds();
        var day = days.PeriodStart(now).ToUnixTimeSeconds();
        var saved = await store.ReadAsync(player.AccountId, season, ct).ConfigureAwait(false);
        if (saved is null && move.Action != FarmAction.Show) return new(FarmStatus.StartRequired);
        var current = FarmRuleService.ReadProgress(saved, day);
        if (saved is null)
        {
            var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, [FarmRuleService.StarterReward],
                "牧场初始材料", ct, new(MailDeliveryKey: $"sheep-farm:{season}:{player.AccountId.Value}:starter"));
            if (receipt.MailedCount != FarmRuleService.StarterReward.Count) throw new InvalidOperationException("Farm starter material was not delivered.");
        }
        // Sample only an exact selected session; a reconnect cannot accrue the offline gap.
        if (timerSamples.TryGetValue(player.AccountId, out var sample) && sample.Session == player && sample.Season == season && sample.Revision == configuration.Revision)
            current = FarmRuleService.AdvanceTimer(current, seconds - sample.At, feedSeconds);
        timerSamples[player.AccountId] = (player, season, configuration.Revision, seconds);
        var (status, next, cost) = FarmRuleService.Plan(current, move, feedSeconds);
        MaterialDebit? debit = null;
        if (cost > 0)
        {
            var slot = move.MaterialSlot;
            if (slot is null)
            {
                var carried = await inventory.FindCarriedItemsAsync(player.CharacterId, FarmRuleService.MaterialId, ct);
                slot = carried?.FirstOrDefault(item => item.Count >= cost && !item.Snapshot.Lifetime.IsExpired(now))?.BusinessSlot;
            }
            var consumed = slot is { } source
                ? await materials.ConsumeAsync(player, [new(source, FarmRuleService.MaterialId, cost)], ct)
                : null;
            if (consumed?.Success != true)
            {
                if (current != saved) await store.SaveAsync(player.AccountId, season, current, ct).ConfigureAwait(false);
                return new(FarmStatus.InsufficientFeed, FarmRuleService.View(current, feedSeconds));
            }
            debit = consumed.Debits.Single();
            foreach (var (threshold, item) in FarmRuleService.ReachedRewards(current, next))
            {
                var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, [new(item, 1)],
                    "牧场积分奖励", ct, new(MailDeliveryKey: $"sheep-farm:{season}:{player.AccountId.Value}:score:{threshold}"));
                if (receipt.MailedCount != 1) throw new InvalidOperationException("Farm milestone reward was not delivered.");
            }
        }
        if (status == FarmStatus.FeedCollected)
        {
            var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, [FarmRuleService.TimedReward],
                "牧场计时奖励", ct, new(MailDeliveryKey: $"sheep-farm:{season}:{player.AccountId.Value}:feed:{day}:{next.FeedClaims}"));
            if (receipt.MailedCount != FarmRuleService.TimedReward.Count) throw new InvalidOperationException("Farm timed reward was not delivered.");
        }
        if (next != saved) await store.SaveAsync(player.AccountId, season, next, ct).ConfigureAwait(false);
        return new(status, FarmRuleService.View(next, feedSeconds), debit?.Cost.Slot, debit?.Remaining);
    }
}
