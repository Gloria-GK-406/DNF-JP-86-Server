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
    IDailyResetRuleService days) : IHugePumpkinDomainService
{
    private static int EventId => HugePumpkinEvent.Definition.EventId;
    private const CharacterActivity TownMutationConflicts = CharacterActivity.TradeAccepted
        | CharacterActivity.PrivateStall | CharacterActivity.ExpertStoreOfSession;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct)
    {
        if (npcId != HugePumpkinEvent.FarmerNpcId) return true;
        return towns.Find(session.CharacterId) is { Area: { TownId: HugePumpkinEvent.PlazaTown, AreaId: HugePumpkinEvent.PlazaArea } } member
            && member.Session == session
            && await events.IsOpenAsync<HugePumpkinEvent>(now, ct)
            && await characters.Get(session.CharacterId).ProgressAsync(ct) is { Level: >= HugePumpkinEvent.MinimumLevel };
    }

    public async ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity session,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (run is not { Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary }, ClearOpen: true }
            || !run.ClearParticipants.Any(member => member.CharacterId == session.CharacterId && member.AccountId == session.AccountId)
            || level < HugePumpkinEvent.MinimumLevel || run.Layout.BasisLevel <= 0
            || Math.Abs(level - (int)run.Layout.BasisLevel) > 5)
            return null;

        if (await ActiveSeasonAsync(now, ct) is not { } season || await RemainingHpAsync(season, days.PeriodDay(now), ct) == 0
            || !await configurations.TryRecordConsumedRunAsync(EventId, season.Configuration.SeasonId, session.AccountId, run.RunId.Value, ct))
            return null;

        var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [new(HugePumpkinEvent.Axe, 1)], season.Configuration.Title, ct, mailOverflow: true);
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
            || (action != HugePumpkinAction.Status && (activities.Of(session) & TownMutationConflicts) != 0))
            return new(HugePumpkinOutcome.TownOnly);
        if (await characters.Get(session.CharacterId).ProgressAsync(ct) is not { Level: >= HugePumpkinEvent.MinimumLevel })
            return new(HugePumpkinOutcome.LevelTooLow);

        var maximum = season.Rules.MaximumHp;
        var day = days.PeriodDay(now);
        var hp = await RemainingHpAsync(season, day, ct);
        var current = new HugePumpkinResult(hp == 0 ? HugePumpkinOutcome.Defeated : HugePumpkinOutcome.Ready, maximum, hp);
        if (action == HugePumpkinAction.Status || (action == HugePumpkinAction.Hit && hp == 0))
            return current;

        var hit = action == HugePumpkinAction.Hit;
        var cost = hit ? HugePumpkinEvent.Axe : HugePumpkinEvent.Fragment;
        var carried = await inventory.FindCarriedItemsAsync(session.CharacterId, cost, ct);
        var item = carried?.FirstOrDefault(x => x.Count > 0 && x.BusinessSlot is not null && !x.Snapshot.Lifetime.IsExpired(now));
        if (item?.BusinessSlot is not { } slot)
            return current with { Outcome = hit ? HugePumpkinOutcome.NoAxe : HugePumpkinOutcome.NoFragment };
        var debit = await materials.ConsumeAsync(session, [new(slot, cost, 1)], ct);
        if (!debit.Success)
            return current with { Outcome = hit ? HugePumpkinOutcome.NoAxe : HugePumpkinOutcome.NoFragment };

        var title = season.Configuration.Title;
        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [new(hit ? HugePumpkinEvent.Fragment : HugePumpkinEvent.Candy, 1)], title, ct, mailOverflow: true);
        if (!hit)
            return current with { Outcome = HugePumpkinOutcome.Traded, Debit = debit.Debits.Single(), Delivery = reward };

        var remaining = hp - 1;
        var stageReward = remaining == 0 ? 2 * season.Rules.StageCandy
            : remaining == maximum / 2 ? season.Rules.StageCandy : 0;
        if (stageReward > 0)
            await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
                [new(HugePumpkinEvent.Candy, stageReward)], title, ct);
        await progress.RecordHitAsync(season.Configuration.SeasonId, day, session.CharacterId, remaining, ct);
        return new(HugePumpkinOutcome.Hit, maximum, remaining)
        {
            Debit = debit.Debits.Single(), Delivery = reward, StageReward = stageReward,
        };
    }

    public async ValueTask<int?> DailyBuffAsync(CharacterId characterId, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveSeasonAsync(now, ct) is not { } season) return null;
        var yesterday = days.PeriodDay(now).AddDays(-1);
        if (await progress.RemainingHpAsync(season.Configuration.SeasonId, yesterday, characterId, ct) is not { } hp)
            return null;

        // A21 lights segments through the truncated fill index, inclusive. Every two segments share a color.
        // At exactly 25% the third segment is yellow, so award the third tier. Defeat keeps the highest tier.
        var tiers = HugePumpkinDailyBuff.Tiers;
        var last = tiers.Count - 1;
        var bandFromLeft = Math.Min(hp * tiers.Count / season.Rules.MaximumHp, last);
        return tiers[last - bandFromLeft];
    }

    private async ValueTask<Season?> ActiveSeasonAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<HugePumpkinEvent>(now, ct)) return null;
        var c = await configurations.ConfigurationAsync(EventId, ct);
        return c is not null && HugePumpkinEvent.FrozenRules(c) is { } rules ? new(c, rules) : null;
    }

    private async ValueTask<int> RemainingHpAsync(Season season, DateOnly day, CancellationToken ct) =>
        await progress.RemainingHpAsync(season.Configuration.SeasonId, day, participant: null, ct) ?? season.Rules.MaximumHp;

    private sealed record Season(EventConfiguration Configuration, HugePumpkinEvent.Rules Rules);
}
