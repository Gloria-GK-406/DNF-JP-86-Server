using System.Security.Cryptography;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class FishingDomainService(FishingRules rules, IEventManagementDomainService events,
    IEventPersistence configurations, IFishingPersistence days, IDailyResetRuleService reset,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterDomainService characters,
    ICharacterBusinessInventoryDomainService inventory, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery, ICharacterActivityAdmission admission,
    ISelectedSessionDomainService sessions, FishingPondRewards pondRewards) : IFishingDomainService
{
    private readonly Guid instanceId = Guid.NewGuid();

    public async ValueTask<FishingResult> PlayAsync(SelectedSessionIdentity session, FishingAction action, int tier,
        DateTimeOffset now, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct);
        if (!await events.IsOpenAsync<FishingEvent>(now, ct))
            return new("钓鱼活动未开放。");
        if (rules.Native)
            return new("请在原生活动窗口领取鱼饵，在暗黑城的池塘钓鱼。");
        var configuration = await configurations.ConfigurationAsync(FishingEvent.Definition.EventId, ct)
            ?? FishingEvent.Definition.InitialConfiguration;
        var day = reset.PeriodDay(now);
        var state = await days.GetAsync(session.AccountId, configuration.SeasonId, day, ct);
        var pending = state.Pending is { } cast && cast.InstanceId == instanceId
            && cast.CharacterId == session.CharacterId.Value && cast.Connection == session.ConnectionId.Value
            && cast.Generation == session.ConnectionGeneration && cast.Revision == configuration.Revision ? cast : null;

        ValueTask Save(FishingDay next) => days.SaveAsync(session.AccountId, configuration.SeasonId, day, next, ct);

        if (action == FishingAction.Cancel)
        {
            if (pending is null) return new("没有待收的鱼线。");
            await Save(state with { Pending = null });
            return new("已收起鱼竿，鱼饵未消耗。");
        }

        if (runtime.StandingOf(session) is not { } standing || standing.Area.TownId != rules.TownId
            || standing.Area.Instance != 0)
            return new("请到活动城镇再参与钓鱼。");
        if (admission.Conflict(ActivityAdmission.Fishing, session) is not null)
            return new("当前活动状态无法钓鱼或兑换。");
        if (await characters.Get(session.CharacterId).ProgressAsync(ct) is not { } character || character.Level < rules.MinimumLevel)
            return new($"钓鱼要求角色达到 {rules.MinimumLevel} 级。");

        switch (action)
        {
            case FishingAction.Help:
                return new($"今日已收竿 {state.Attempts}/{rules.DailyAttempts}。"
                    + " !fish bait 领饵，!fish cast 1/2/3 抛竿，!fish reel 收竿，!fish cancel 取消，!fish exchange 2/3 兑换。");
            case FishingAction.Bait:
                if (state.BaitClaimed) return new("本账号已领过今日鱼饵。");
                var bait = await Grant(session, FishingRules.Baits[0], rules.DailyBait, ct);
                await Save(state with { BaitClaimed = true });
                return new($"已领取鱼饵 ×{rules.DailyBait}。", Delivery: bait);
            case FishingAction.Cast:
                if (tier < 1 || tier > FishingRules.Baits.Count) return new("鱼饵档位为 1、2 或 3。");
                if (state.Attempts >= rules.DailyAttempts) return new("今日收竿次数已用完。");
                if (pending is not null && pending.Area == standing.Area.AreaId && pending.EndsAt > now)
                    return new("鱼线已抛出，请收竿或取消。");
                if ((await Costs(session, [FishingRules.Baits[tier - 1]], 1, now, ct)).Count == 0)
                    return new("所选档位鱼饵不足。");
                var ready = now.AddSeconds(rules.WaitSeconds);
                var catchItem = FishingRules.Catch(tier, RandomNumberGenerator.GetInt32(100));
                await Save(state with { Pending = new(instanceId, session.CharacterId.Value, session.ConnectionId.Value,
                    session.ConnectionGeneration, standing.Area.AreaId, configuration.Revision, tier,
                    catchItem, ready, ready.AddSeconds(rules.ReelSeconds)) });
                return new($"已抛竿，等待 {rules.WaitSeconds} 秒后收竿。鱼咬饵后有 {rules.ReelSeconds} 秒。");
            case FishingAction.Reel:
                if (pending is null || pending.Area != standing.Area.AreaId)
                    return new("没有待收的鱼线。请重新抛竿。");
                if (now >= pending.EndsAt)
                {
                    await Save(state with { Pending = null });
                    return new("鱼已游走，鱼饵未消耗。");
                }
                if (now < pending.ReadyAt) return new("还在等待鱼咬饵。");
                if (state.Attempts >= rules.DailyAttempts) return new("今日收竿次数已用完。");
                var cost = await Costs(session, [FishingRules.Baits[pending.Tier - 1]], 1, now, ct);
                if (cost.Count == 0) return new("所选档位鱼饵不足。");
                var consumed = await materials.ConsumeAsync(session, cost, ct);
                if (!consumed.Success) return new("鱼饵不可用。");
                var item = pending.CatchItemId;
                var catchDelivery = await Grant(session, item, 1, ct);
                await Save(state with { Pending = null, Attempts = state.Attempts + 1 });
                return new($"收获 {CatchName(item)} ×1。今日已收竿 {state.Attempts + 1}/{rules.DailyAttempts}。", consumed.Debits, catchDelivery);
            case FishingAction.Exchange:
                if (tier is not (2 or 3)) return new("可兑换 2 档或 3 档鱼饵。");
                var required = rules.ExchangeCost * (tier - 1);
                var exchange = await Costs(session, FishingRules.Catches, required, now, ct);
                if (exchange.Count == 0) return new($"鱼获不足，兑换需要 {required} 件鱼获。");
                var exchanged = await materials.ConsumeAsync(session, exchange, ct);
                if (!exchanged.Success) return new("鱼获不可用。");
                var grant = await Grant(session, FishingRules.Baits[tier - 1], rules.ExchangeBait, ct);
                return new($"已兑换 {tier} 档鱼饵 ×{rules.ExchangeBait}。", exchanged.Debits, grant);
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private ValueTask<ItemDeliveryReceipt> Grant(SelectedSessionIdentity session, int item, int count, CancellationToken ct) =>
        delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId, [new(item, count)], "钓鱼", ct,
            mailOverflow: false, ItemDeliveryOptions.FullInventory);

    private async ValueTask<IReadOnlyList<MaterialCost>> Costs(SelectedSessionIdentity session,
        IReadOnlyList<int> itemIds, int count, DateTimeOffset now, CancellationToken ct)
    {
        var costs = new List<MaterialCost>();
        foreach (var itemId in itemIds)
        {
            var items = await inventory.FindCarriedItemsAsync(session.CharacterId, itemId, ct) ?? [];
            foreach (var entry in items.OrderBy(item => item.StorageSlotIndex))
            {
                if (entry.BusinessSlot is not { } slot || !slot.Space.IsCarriedItemSpace()
                    || entry.Snapshot.Lifetime.IsExpired(now)) continue;
                var take = Math.Min(count, entry.Count);
                costs.Add(new(slot, itemId, take));
                count -= take;
                if (count == 0) return costs;
            }
        }
        return [];
    }

    private static string CatchName(int itemId) => itemId switch
    {
        490003474 => "易拉罐",
        490003451 => "青花鱼",
        490003452 => "黑鲷",
        490003453 => "鲨鱼",
        490003454 => "鲸鲨",
        _ => throw new ArgumentOutOfRangeException(nameof(itemId)),
    };
}
