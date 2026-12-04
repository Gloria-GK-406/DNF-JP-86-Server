using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class DailyBossTowerDomainService(IEventManagementDomainService activity,
    IDailyResetRuleService day, IUsageQuotaDomainService progress, IEventService events,
    IItemDeliveryDomainService delivery, DailyBossTowerRuleService rules, DailyBossTowerRewardRules rewards)
    : IDailyBossTowerDomainService
{
    public async ValueTask RecordRecommendedClearAsync(AccountId account, CharacterId character,
        DungeonRunState run, int level, DateTimeOffset at, CancellationToken ct)
    {
        if (run is not { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
            || !run.ClearParticipants.Any(member => member.AccountId == account && member.CharacterId == character)
            || !await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return;

        var period = day.PeriodDay(at);
        var previous = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower("recommended-clears", period), ct)
            .ConfigureAwait(false);
        var count = (previous?.UsedCount ?? 0) + 1;
        if (count > DailyBossTowerRewardRules.LastTicketClear
            || !await rules.IsRecommendedAsync(run.Layout.DungeonId, level, ct).ConfigureAwait(false))
            return;

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, "recommended-clears", previous, count), ct)
            .ConfigureAwait(false);
        if (DailyBossTowerRewardRules.GrantsTicketAt(count))
            await MailAsync(account, character, period, $"ticket-{count}", rules.TicketItemId, 1,
                $"每日首领塔：推荐地下城通关 {count} 次", ct).ConfigureAwait(false);
    }

    public async ValueTask RewardTowerCompletionAsync(AccountId account, CharacterId character,
        TowerCompletion completion, CancellationToken ct)
    {
        if (completion.Reason != TowerEndReason.Completed
            || !await activity.IsOpenAsync<DailyBossTowerEvent>(completion.CompletedAt, ct).ConfigureAwait(false))
            return;

        var period = day.PeriodDay(completion.CompletedAt);
        if (await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower("tower-clear", period), ct)
                .ConfigureAwait(false) is not null)
            return;

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, "tower-clear", null, 1), ct)
            .ConfigureAwait(false);
        await MailAsync(account, character, period, "tower-clear", DailyBossTowerRewardRules.FragmentItemId, rewards.ClearFragments,
            "每日首领塔：首次通关", ct).ConfigureAwait(false);
    }

    private async ValueTask MailAsync(AccountId account, CharacterId character, DateOnly period,
        string reward, int item, int count, string subject, CancellationToken ct)
    {
        var key = FormattableString.Invariant($"daily-boss-tower:{period:yyyy-MM-dd}:{character.Value}:{reward}");
        await delivery.DeliverAsync(account, character, [new(item, count)], subject, ct,
            ItemDeliveryMode.MailOnly, new(null, key)).ConfigureAwait(false);
    }
}
