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
        if (action == BingoAction.Help || action == BingoAction.Open && number is < 1 or > 5
            || action == BingoAction.Claim && number is < 1 or > 8)
            return new(BingoStatus.Help);

        var parameters = rules.Read(configuration);
        var day = days.PeriodDay(now);
        var week = WeekOf(day);
        var saved = await store.ReadAsync(player.AccountId, configuration.SeasonId, week, ct);
        var progress = ForDay(saved, day);
        var status = BingoStatus.Ready;
        var drawn = 0;
        if (action == BingoAction.Open)
        {
            if (progress.Cubes == 0) status = BingoStatus.NoCube;
            else if (BingoBoard.DrawIndex(progress, number) is var index && index >= 0)
            {
                drawn = progress.Board[index];
                progress = progress with { Cubes = progress.Cubes - 1, Marks = progress.Marks | (1 << index) };
                status = BingoStatus.Opened;
            }
            else status = BingoStatus.EmptyBand;
        }
        else if (action == BingoAction.Claim)
        {
            var stage = 1 << (number - 1);
            if ((progress.ClaimedStages & stage) != 0) status = BingoStatus.AlreadyClaimed;
            else if (BingoBoard.CountLines(progress.Marks) < number) status = BingoStatus.NotEarned;
            else
            {
                var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, [], "数字揭秘赢好礼奖励", ct,
                    new(MailDeliveryKey: $"bingo:{configuration.SeasonId}:{player.AccountId.Value}:{week}:{number}")
                    {
                        MailBody = $"已完成数字揭秘赢好礼第 {number} 档。",
                        MailGold = parameters.GoldPerLine,
                        MailExpiresAt = now.AddDays(15),
                        AllowEmptyMail = true,
                    });
                if (receipt.MailIds.Count != 1)
                    throw new InvalidDataException("Bingo reward was not delivered in one mail.");
                progress = progress with { ClaimedStages = progress.ClaimedStages | stage };
                status = BingoStatus.Claimed;
            }
        }
        if (progress != saved) await store.SaveAsync(player.AccountId, configuration.SeasonId, week, progress, ct);
        return new(status, new(progress, BingoBoard.CountLines(progress.Marks), parameters.DailyCubes, parameters.GoldPerLine), drawn);
    }

    public async ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset at, CancellationToken ct)
    {
        if (run.RunId.Value == Guid.Empty || !run.ClearOpen || !run.Layout.ConsumesFatigue
            || run.Layout is not { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary }
            || !run.ClearParticipants.Any(member => member.AccountId == account && member.CharacterId == character))
            return;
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
        var week = WeekOf(day);
        var progress = ForDay(await store.ReadAsync(account, configuration.SeasonId, week, ct), day);
        if (progress.Earned >= rules.Read(configuration).DailyCubes) return;
        await store.SaveAsync(account, configuration.SeasonId, week,
            progress with { Earned = progress.Earned + 1, Cubes = progress.Cubes + 1 }, ct);
    }

    private static BingoProgress ForDay(BingoProgress? saved, DateOnly day) => saved switch
    {
        null => BingoBoard.Create(day.DayNumber),
        { } current when current.Day == day.DayNumber => current,
        { } old => old with { Day = day.DayNumber, Earned = 0, Cubes = 0 },
    };

    private static int WeekOf(DateOnly day) => BingoNativeRules.Week(day);
}
