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
    private const string LegacyClears = "recommended-clears";
    private const string PageClears = "page-clears";
    private const string PageClaims = "page-claims";

    public async ValueTask<DailyBossTowerTicketProgress?> ReadTicketProgressAsync(CharacterId character,
        DateTimeOffset at, CancellationToken ct)
    {
        if (!await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return null;

        var period = day.PeriodDay(at);
        var (clears, legacyClaims) = await ReadClearsAsync(character, period, ct).ConfigureAwait(false);
        var claims = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClaims, period), ct).ConfigureAwait(false);
        return new(clears, legacyClaims | (claims?.UsedCount ?? 0));
    }

    public async ValueTask<ItemDeliveryReceipt?> ClaimTicketAsync(AccountId account, CharacterId character, uint tier,
        DateTimeOffset at, CancellationToken ct)
    {
        if (tier > 1 || !await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return null;

        var period = day.PeriodDay(at);
        var (clears, legacyClaims) = await ReadClearsAsync(character, period, ct).ConfigureAwait(false);
        var threshold = tier == 0 ? DailyBossTowerRewardRules.FirstTicketClear : DailyBossTowerRewardRules.LastTicketClear;
        var flag = 1 << (int)tier;
        if (clears < threshold || (legacyClaims & flag) != 0)
            return null;

        var previous = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClaims, period), ct).ConfigureAwait(false);
        var claimed = previous?.UsedCount ?? 0;
        if ((claimed & flag) != 0)
            return null;

        ItemDeliveryReceipt receipt;
        try
        {
            receipt = await delivery.DeliverAsync(account, character, [new(rules.TicketItemId, 1)],
                "每日首领塔", ct, ItemDeliveryMode.InventoryOnly).ConfigureAwait(false);
        }
        catch (ContainerAdditionException error) when (error.Reason == ContainerAdditionFailure.NoRoom)
        {
            // Delivery marks its transaction for rollback. The claim remains available.
            return null;
        }

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, PageClaims, previous, claimed | flag), ct)
            .ConfigureAwait(false);
        return receipt;
    }

    public async ValueTask RecordRecommendedClearAsync(AccountId account, CharacterId character,
        DungeonRunState run, int level, DateTimeOffset at, CancellationToken ct)
    {
        if (run is not { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
            || !run.ClearParticipants.Any(member => member.AccountId == account && member.CharacterId == character)
            || !await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return;

        var period = day.PeriodDay(at);
        var legacy = await ReadLegacyClearsAsync(character, period, ct).ConfigureAwait(false);
        var previous = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClears, period), ct)
            .ConfigureAwait(false);
        var count = (previous?.UsedCount ?? 0) + 1;
        if (legacy + count > DailyBossTowerRewardRules.LastTicketClear
            || !await rules.IsRecommendedAsync(run.Layout.DungeonId, level, ct).ConfigureAwait(false))
            return;

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, PageClears, previous, count), ct)
            .ConfigureAwait(false);
        await events.EnqueueAsync(new DailyBossTowerTicketProgressChanged(character), ct).ConfigureAwait(false);
    }

    private async ValueTask<int> ReadLegacyClearsAsync(CharacterId character, DateOnly period, CancellationToken ct) =>
        (await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(LegacyClears, period), ct).ConfigureAwait(false))?.UsedCount ?? 0;

    private async ValueTask<(int Clears, int LegacyClaims)> ReadClearsAsync(CharacterId character, DateOnly period, CancellationToken ct)
    {
        // Every legacy milestone was mailed in the same transaction that recorded that clear.
        var legacy = await ReadLegacyClearsAsync(character, period, ct).ConfigureAwait(false);
        var current = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClears, period), ct).ConfigureAwait(false);
        var flags = legacy >= DailyBossTowerRewardRules.LastTicketClear ? 3
            : legacy >= DailyBossTowerRewardRules.FirstTicketClear ? 1 : 0;
        return (legacy + (current?.UsedCount ?? 0), flags);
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
