using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinDomainService(IEventManagementDomainService events, IEventPersistence configurations,
    IHugePumpkinPersistence progress, ICharacterDomainService characters,
    ITownAreaDomainService towns, ICharacterActivityQuery activities, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery,
    IDailyResetRuleService days, HugePumpkinRuleService rules) : IHugePumpkinDomainService
{
    private static int EventId => HugePumpkinEvent.Definition.EventId;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.OwnsShop(npcId)) return true;
        return towns.Find(session.CharacterId) is { } member && member.Session == session
            && rules.IsPlaza(member.Area.TownId, member.Area.AreaId)
            && await events.IsOpenAsync<HugePumpkinEvent>(now, ct)
            && await characters.Get(session.CharacterId).ProgressAsync(ct) is { } character && rules.CanParticipate(character.Level);
    }

    public async ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity session,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (rules.AxeForClear(run, level) is not { } axe
            || !run.ClearParticipants.Any(member => member.CharacterId == session.CharacterId && member.AccountId == session.AccountId))
            return null;

        if (await ActiveSeasonAsync(now, ct) is not { } season || await RemainingHpAsync(season, days.PeriodDay(now), ct) == 0
            || !await configurations.TryRecordConsumedRunAsync(EventId, season.Configuration.SeasonId, session.AccountId, run.RunId.Value, ct))
            return null;

        var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [axe], season.Configuration.Title, ct, mailOverflow: true);
        return receipt with
        {
            Message = receipt.MailedCount > 0
                ? "巨型南瓜：魔法斧子已寄到邮箱。回城后输入 !pumpkin 查看活动。"
                : "巨型南瓜：获得魔法斧子 ×1。回城后输入 !pumpkin 查看活动。",
        };
    }

    public async ValueTask<HugePumpkinResult> ActAsync(SelectedSessionIdentity session, HugePumpkinAction action,
        DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveSeasonAsync(now, ct) is not { } season)
            return new(HugePumpkinOutcome.Closed);
        if (towns.Find(session.CharacterId)?.Session != session
            || !rules.AllowsTownAction(action, activities.Of(session)))
            return new(HugePumpkinOutcome.TownOnly);
        if (await characters.Get(session.CharacterId).ProgressAsync(ct) is not { } character || !rules.CanParticipate(character.Level))
            return new(HugePumpkinOutcome.LevelTooLow);

        var maximum = season.Rules.MaximumHp;
        var day = days.PeriodDay(now);
        var hp = await RemainingHpAsync(season, day, ct);
        var current = new HugePumpkinResult(hp == 0 ? HugePumpkinOutcome.Defeated : HugePumpkinOutcome.Ready, maximum, hp);
        if (action == HugePumpkinAction.Status || (action == HugePumpkinAction.Hit && hp == 0))
            return current;

        var hit = action == HugePumpkinAction.Hit;
        var exchange = rules.ExchangeFor(action);
        var carried = await inventory.FindCarriedItemsAsync(session.CharacterId, exchange.CostItemId, ct);
        var item = carried?.FirstOrDefault(x => x.Count > 0 && x.BusinessSlot is not null && !x.Snapshot.Lifetime.IsExpired(now));
        if (item?.BusinessSlot is not { } slot)
            return current with { Outcome = exchange.MissingCost };
        var debit = await materials.ConsumeAsync(session, [new(slot, exchange.CostItemId, 1)], ct);
        if (!debit.Success)
            return current with { Outcome = exchange.MissingCost };

        var title = season.Configuration.Title;
        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [exchange.Reward], title, ct, mailOverflow: true);
        if (!hit)
            return current with { Outcome = HugePumpkinOutcome.Traded, Debit = debit.Debits.Single(), Delivery = reward };

        var (remaining, stageReward) = rules.ApplyHit(hp, season.Rules);
        if (stageReward is { } grant)
            await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [grant], title, ct);
        await progress.RecordHitAsync(season.Configuration.SeasonId, day, session.CharacterId, remaining, ct);
        return new(HugePumpkinOutcome.Hit, maximum, remaining)
        {
            Debit = debit.Debits.Single(), Delivery = reward, StageReward = stageReward?.Count ?? 0,
        };
    }

    public async ValueTask<HugePumpkinBuffState> DailyBuffAsync(CharacterId characterId, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveSeasonAsync(now, ct) is not { } season) return rules.NoDailyBuff();
        var yesterday = days.PeriodDay(now).AddDays(-1);
        return await progress.RemainingHpAsync(season.Configuration.SeasonId, yesterday, characterId, ct) is { } hp
            ? rules.DailyBuff(hp, season.Rules) : rules.NoDailyBuff();
    }

    private async ValueTask<Season?> ActiveSeasonAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<HugePumpkinEvent>(now, ct)) return null;
        var c = await configurations.ConfigurationAsync(EventId, ct);
        return c is not null && rules.FrozenRules(c) is { } frozen ? new(c, frozen) : null;
    }

    private async ValueTask<int> RemainingHpAsync(Season season, DateOnly day, CancellationToken ct) =>
        await progress.RemainingHpAsync(season.Configuration.SeasonId, day, participant: null, ct) ?? season.Rules.MaximumHp;

    private sealed record Season(EventConfiguration Configuration, HugePumpkinSeasonRules Rules);
}
