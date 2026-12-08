using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class SnorkelingDomainService(IEventPersistence configuration, IEventManagementDomainService events,
    ISnorkelingPersistence progress, IDailyResetRuleService days, SnorkelingRuleService rules,
    IOnlineCharacterRuntimeDomainService characters, IOpeningInventoryDomainService inventory,
    IItemDeliveryDomainService delivery) : ISnorkelingDomainService
{
    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId,
        DateTimeOffset now, CancellationToken ct) =>
        npcId != SnorkelingContent.NpcId
        || (characters.StandingOf(session)?.Position is { TownId: var town, AreaId: var area }
            && SnorkelingContent.IsShopArea(town, area)
            && await events.IsOpenAsync<SnorkelingEvent>(now, ct).ConfigureAwait(false));

    public async ValueTask<NpcShopPurchaseKey> ScopePurchaseCounterAsync(NpcShopPurchaseKey key, CancellationToken ct)
    {
        if (key.NpcId != SnorkelingContent.NpcId
            || await configuration.ConfigurationAsync(SnorkelingEvent.Definition.EventId, ct).ConfigureAwait(false) is not { } season)
            return key;

        // The upgrade tiers span the season, and all chance-ticket templates share the daily limit.
        var chanceTicket = SnorkelingContent.IsChanceTicket(key.ItemId);
        var phase = chanceTicket || key.ItemId == SnorkelingContent.UpgradeTicket ? 0 : SnorkelingEvent.Phase(season);
        return key with
        {
            ItemId = chanceTicket ? SnorkelingContent.ChanceTicket(1) : key.ItemId,
            Period = $"{season.SeasonId}:{phase}:{key.Period}",
        };
    }

    public async ValueTask<SnorkelingProgress?> ReadAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        return season is null ? null : await ReadDayAsync(account, season.SeasonId, now, ct).ConfigureAwait(false);
    }

    public async ValueTask<SnorkelingResult?> DiveAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (characters.StandingOf(session) is null) return null;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return null;
        var current = await ReadDayAsync(session.AccountId, season.SeasonId, now, ct).ConfigureAwait(false);
        if (current.Remaining == 0) return null;
        var next = current with { DivesToday = current.DivesToday + 1, TotalDives = checked(current.TotalDives + 1) };

        var phase = SnorkelingEvent.Phase(season);
        var result = SnorkelingRuleService.Draw(current.EquipmentLevel, Random.Shared.Next(1000));
        var grant = result == 0 ? new ItemDeliveryGrant(SnorkelingContent.Coral(phase), 3)
            : new ItemDeliveryGrant(SnorkelingContent.Fish(result), 1);
        ItemDeliveryGrant[] grants = next.TotalDives == SnorkelingContent.Milestone
            ? [grant, new(SnorkelingContent.MilestoneItem, 1)] : [grant];
        await progress.SaveAsync(session.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, grants, season.Title, ct,
            new(null, $"snorkeling:{session.AccountId.Value}:{season.SeasonId}:{next.TotalDives}")
            {
                MailExpiresAt = now.AddDays(15),
            }).ConfigureAwait(false);
        return new(next, result + 5);
    }

    public async ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now, CancellationToken ct)
    {
        if (run == Guid.Empty || await OpenSeasonAsync(now, ct).ConfigureAwait(false) is null
            || !await rules.RecommendedAsync(dungeonId, level, ct).ConfigureAwait(false)) return;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await OpenSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return;
        var current = await ReadDayAsync(account, season.SeasonId, now, ct).ConfigureAwait(false);
        if (current.RecommendedClears == SnorkelingContent.MaxDives
            || !await progress.TryRecordClearAsync(SnorkelingEvent.Definition.EventId, account, season.SeasonId, run, ct)
                .ConfigureAwait(false)) return;
        await progress.SaveAsync(account, season.SeasonId, current with { RecommendedClears = current.RecommendedClears + 1 }, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<OpeningInventoryReceipt> UseTicketAsync(SelectedSessionIdentity session, BusinessSlot slot,
        bool upgrade, DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        if (characters.StandingOf(session) is null)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Snorkeling tickets require town.");
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false)
            ?? throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Snorkeling is closed.");
        var item = await inventory.SourceAsync(session, slot, now, ct).ConfigureAwait(false);
        var expected = upgrade ? SnorkelingContent.UpgradeTicket : SnorkelingContent.ChanceTicket(SnorkelingEvent.Phase(season));
        if (item.ItemId != expected)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Wrong snorkeling ticket for this action or phase.");
        var current = await ReadDayAsync(session.AccountId, season.SeasonId, now, ct).ConfigureAwait(false);
        if (upgrade ? current.EquipmentLevel >= SnorkelingContent.MaxEquipmentLevel : current.TicketUsed)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Snorkeling ticket limit reached.");
        var next = upgrade ? current with { EquipmentLevel = current.EquipmentLevel + 1 }
            : current with { TicketUsed = true };
        await progress.SaveAsync(session.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        return (await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(slot, expected, 1)], now, footprint, ct)
            .ConfigureAwait(false)).Inventory;
    }

    private async ValueTask<EventConfiguration?> OpenSeasonAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<SnorkelingEvent>(now, ct).ConfigureAwait(false)
            ? await configuration.ConfigurationAsync(SnorkelingEvent.Definition.EventId, ct).ConfigureAwait(false) : null;

    private async ValueTask<SnorkelingProgress> ReadDayAsync(AccountId account, string season, DateTimeOffset now, CancellationToken ct) =>
        (await progress.ReadAsync(account, season, ct).ConfigureAwait(false)).ForDay(days.PeriodStart(now).ToUnixTimeSeconds());
}
