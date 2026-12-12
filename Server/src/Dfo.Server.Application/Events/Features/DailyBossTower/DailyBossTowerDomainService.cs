using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class DailyBossTowerDomainService(IEventManagementDomainService activity,
    IDailyResetRuleService day, IUsageQuotaDomainService progress, IEventService events,
    IItemDeliveryDomainService delivery, DailyBossTowerRuleService rules)
    : IDailyBossTowerDomainService, IBossTowerCompletionParticipant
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
        if (!await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return null;

        var period = day.PeriodDay(at);
        var (clears, legacyClaims) = await ReadClearsAsync(character, period, ct).ConfigureAwait(false);
        if (rules.TicketClaim(tier, clears, legacyClaims) is not { } claim)
            return null;

        var previous = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClaims, period), ct).ConfigureAwait(false);
        var claimed = previous?.UsedCount ?? 0;
        if ((claimed & claim.Flag) != 0)
            return null;

        ItemDeliveryReceipt receipt;
        try
        {
            receipt = await delivery.GrantToInventoryAsync(account, character, [claim.Reward],
                "每日首领塔", ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        }
        catch (ContainerAdditionException error) when (error.Reason == ContainerAdditionFailure.NoRoom)
        {
            // Delivery marks its transaction for rollback. The claim remains available.
            return null;
        }

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, PageClaims, previous, claimed | claim.Flag), ct)
            .ConfigureAwait(false);
        return receipt;
    }

    public async ValueTask RecordRecommendedClearAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        var (character, at) = (clear.Character, clear.SettledAt);
        if (clear is not { IsOrdinaryClear: true, Participated: true }
            || !await activity.IsOpenAsync<DailyBossTowerEvent>(at, ct).ConfigureAwait(false))
            return;

        var period = day.PeriodDay(at);
        var legacy = await ReadLegacyClearsAsync(character, period, ct).ConfigureAwait(false);
        var previous = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClears, period), ct)
            .ConfigureAwait(false);
        var recorded = previous?.UsedCount ?? 0;
        if (!rules.CanRecordAnotherClear(legacy + recorded)
            || !await rules.IsRecommendedAsync(clear.DungeonId, clear.SettlementLevel, ct).ConfigureAwait(false))
            return;

        await events.DirectAsync(new DailyBossTowerProgressRecorded(character, period, PageClears, previous, recorded + 1), ct)
            .ConfigureAwait(false);
        await events.EnqueueAsync(new DailyBossTowerTicketProgressChanged(character), ct).ConfigureAwait(false);
    }

    private async ValueTask<int> ReadLegacyClearsAsync(CharacterId character, DateOnly period, CancellationToken ct) =>
        (await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(LegacyClears, period), ct).ConfigureAwait(false))?.UsedCount ?? 0;

    private async ValueTask<(int Clears, int LegacyClaims)> ReadClearsAsync(CharacterId character, DateOnly period, CancellationToken ct)
    {
        var legacy = await ReadLegacyClearsAsync(character, period, ct).ConfigureAwait(false);
        var current = await progress.ReadAsync(character, UsageQuotaKey.DailyBossTower(PageClears, period), ct).ConfigureAwait(false);
        return (legacy + (current?.UsedCount ?? 0), rules.LegacyClaimFlags(legacy));
    }

    /// <summary>The day's first completed tower earns the extra reward, committed with the tower settlement.</summary>
    public async ValueTask SettleAsync(AccountId account, CharacterId character,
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
        var key = FormattableString.Invariant($"daily-boss-tower:{period:yyyy-MM-dd}:{character.Value}:tower-clear");
        await delivery.GrantByMailAsync(account, character, [rules.TowerCompletionReward], "每日首领塔：首次通关", ct,
            new(null, key)).ConfigureAwait(false);
    }
}
