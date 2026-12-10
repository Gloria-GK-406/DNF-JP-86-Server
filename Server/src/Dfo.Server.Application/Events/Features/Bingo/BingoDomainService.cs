using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoDomainService(IEventPersistence events, IBingoPersistence store, IEventPeriodRuleService periods,
    IDailyResetRuleService days, BingoRuleService rules, IItemDeliveryDomainService delivery, TimeProvider clock,
    BingoNativeSettings nativeSettings, BingoNativeDomainService native, BingoTownNpcRuleService npcRules,
    ITownAreaDomainService location, IEventManagementDomainService management)
    : IBingoDomainService
{
    private static int EventId => BingoEvent.Definition.EventId;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!npcRules.IsGuide(npcId)) return true;
        if (!npcRules.Enabled || location.Find(player.CharacterId) is not { } member || member.Session != player)
            return false;
        var eventOpen = await management.IsOpenAsync<BingoEvent>(at, ct).ConfigureAwait(false);
        return await npcRules.AllowsShopAsync(member.Area.TownId, member.Area.AreaId, eventOpen, ct).ConfigureAwait(false);
    }

    public async ValueTask<BingoResult> PlayAsync(SelectedSessionIdentity player, BingoAction action, int number, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await events.AcquireWriteAsync(ct);
        var configuration = await events.ConfigurationAsync(EventId, ct);
        if (configuration is null || !periods.IsActive(configuration, now)) return new(BingoStatus.Closed);
        if (nativeSettings.Enabled) return new(BingoStatus.NativeBoard);
        if (!rules.IsTextActionValid(action, number)) return new(BingoStatus.Help);

        var day = days.PeriodDay(now);
        var week = rules.WeekOf(day);
        var saved = await store.ReadAsync(player.AccountId, configuration.SeasonId, week, ct);
        var (status, view, drawn) = rules.PlayText(rules.ForTextDay(saved, day), configuration, action, number);
        if (status == BingoStatus.Claimed)
        {
            var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, [], "数字揭秘赢好礼奖励", ct,
                new(MailDeliveryKey: $"bingo:{configuration.SeasonId}:{player.AccountId.Value}:{week}:{number}")
                {
                    MailBody = $"已完成数字揭秘赢好礼第 {number} 档。",
                    MailGold = view.GoldPerLine,
                    MailExpiresAt = now.AddDays(15),
                    AllowEmptyMail = true,
                });
            if (receipt.MailIds.Count != 1)
                throw new InvalidDataException("Bingo reward was not delivered in one mail.");
        }
        if (view.Progress != saved)
            await store.SaveAsync(player.AccountId, configuration.SeasonId, week, view.Progress, ct);
        return new(status, view, drawn);
    }

    public async ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset at, CancellationToken ct)
    {
        if (!rules.IsEligibleClear(run, account, character)) return;
        await events.AcquireWriteAsync(ct);
        var configuration = await events.ConfigurationAsync(EventId, ct);
        if (configuration is null || !periods.IsActive(configuration, at)
            || !await rules.IsRecommendedAsync(run.Layout.DungeonId, level, ct)
            || !await events.TryRecordConsumedRunAsync(EventId, configuration.SeasonId, account, run.RunId.Value, ct))
            return;
        if (nativeSettings.Enabled)
        {
            await native.RecordClearAsync(account, configuration, at, ct).ConfigureAwait(false);
            return;
        }
        var day = days.PeriodDay(at);
        var week = rules.WeekOf(day);
        var progress = rules.ForTextDay(await store.ReadAsync(account, configuration.SeasonId, week, ct), day);
        if (rules.CountTextClear(progress, configuration) is { } progressed)
            await store.SaveAsync(account, configuration.SeasonId, week, progressed, ct);
    }
}
