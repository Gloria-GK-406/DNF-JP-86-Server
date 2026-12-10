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
    public bool IsShopNpc(int npcId) => SnorkelingRuleService.IsShopNpc(npcId);

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId,
        DateTimeOffset now, CancellationToken ct) =>
        !SnorkelingRuleService.IsShopNpc(npcId)
        || (characters.StandingOf(session)?.Position is { TownId: var town, AreaId: var area }
            && SnorkelingRuleService.IsShopArea(town, area)
            && await events.IsOpenAsync<SnorkelingEvent>(now, ct).ConfigureAwait(false));

    public async ValueTask<NpcShopPurchaseKey> ScopePurchaseCounterAsync(NpcShopPurchaseKey key, CancellationToken ct)
    {
        if (!SnorkelingRuleService.IsShopNpc(key.NpcId)
            || await configuration.ConfigurationAsync(SnorkelingEvent.Definition.EventId, ct).ConfigureAwait(false) is not { } season)
            return key;

        return SnorkelingRuleService.ScopePurchaseCounter(key, season.SeasonId, SnorkelingEvent.Phase(season));
    }

    public async ValueTask<SnorkelingState?> ReadAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return null;
        var current = await ReadDayAsync(account, season.SeasonId, now, ct).ConfigureAwait(false);
        return SnorkelingRuleService.Snapshot(current);
    }

    public async ValueTask<SnorkelingResult?> DiveAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (characters.StandingOf(session) is null) return null;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return null;
        var current = await ReadDayAsync(session.AccountId, season.SeasonId, now, ct).ConfigureAwait(false);
        if (SnorkelingRuleService.AdvanceDive(current) is not { } next) return null;

        var (caught, grants) = SnorkelingRuleService.DrawReward(SnorkelingEvent.Phase(season), current.EquipmentLevel,
            next.TotalDives, Random.Shared.Next(SnorkelingRuleService.DrawRange));
        await progress.SaveAsync(session.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, grants, season.Title, ct,
            new(null, $"snorkeling:{session.AccountId.Value}:{season.SeasonId}:{next.TotalDives}")
            {
                MailExpiresAt = now + SnorkelingRuleService.RewardMailLifetime,
            }).ConfigureAwait(false);
        return new(SnorkelingRuleService.Snapshot(next), caught);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now, CancellationToken ct)
    {
        if (run == Guid.Empty || await OpenSeasonAsync(now, ct).ConfigureAwait(false) is null
            || !await rules.RecommendedAsync(dungeonId, level, ct).ConfigureAwait(false)) return false;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await OpenSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return false;
        var current = await ReadDayAsync(account, season.SeasonId, now, ct).ConfigureAwait(false);
        if (SnorkelingRuleService.AdvanceRecommendedClear(current) is not { } next
            || !await configuration.TryRecordConsumedRunAsync(SnorkelingEvent.Definition.EventId, season.SeasonId, account, run, ct)
                .ConfigureAwait(false)) return false;
        await progress.SaveAsync(account, season.SeasonId, next, ct)
            .ConfigureAwait(false);
        return true;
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
        var current = await ReadDayAsync(session.AccountId, season.SeasonId, now, ct).ConfigureAwait(false);
        var (next, count) = SnorkelingRuleService.UseTicket(SnorkelingEvent.Phase(season), upgrade, item.ItemId, current);
        await progress.SaveAsync(session.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        return (await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(slot, item.ItemId, count)], now, footprint, ct)
            .ConfigureAwait(false)).Inventory;
    }

    private async ValueTask<EventConfiguration?> OpenSeasonAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<SnorkelingEvent>(now, ct).ConfigureAwait(false)
            ? await configuration.ConfigurationAsync(SnorkelingEvent.Definition.EventId, ct).ConfigureAwait(false) : null;

    private async ValueTask<SnorkelingProgress> ReadDayAsync(AccountId account, string season, DateTimeOffset now, CancellationToken ct) =>
        SnorkelingRuleService.ForDay(await progress.ReadAsync(account, season, ct).ConfigureAwait(false),
            days.PeriodStart(now).ToUnixTimeSeconds());
}
