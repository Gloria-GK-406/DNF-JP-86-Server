using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleDomainService(IEventManagementDomainService events, IEventPersistence configuration,
    IJewelryBattlePersistence progress, IDailyResetRuleService days, ISelectedSessionDomainService sessions,
    ICharacterItemUseDomainService places, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery,
    IOpeningInventoryDomainService opening, IRecipeCraftDomainService recipes,
    JewelryBattleRuleService rules, TimeProvider clock) : IJewelryBattleDomainService
{
    public IReadOnlyCollection<int> FragmentItemIds => rules.FragmentItemIds;

    public async ValueTask<OpeningInventoryReceipt> UseFragmentAsync(SelectedSessionIdentity session, BusinessSlot slot,
        DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        var material = await opening.SourceAsync(session, slot, now, ct).ConfigureAwait(false);
        if (!rules.IsFragment(material.ItemId))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "The selected material changed.");
        var crafted = await recipes.CraftAsync(session, slot, 1, now, footprint, ct).ConfigureAwait(false);
        return crafted.Inventory;
    }

    public async ValueTask<JewelryBattleView?> ViewAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return null;
        return rules.View(await ReadAsync(account, season, ct).ConfigureAwait(false), days.PeriodDay(now));
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now,
        CancellationToken ct) => !rules.OwnsShop(npcId)
        || await InSeriaRoomAsync(session, ct).ConfigureAwait(false)
            && await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false);

    public async ValueTask<bool> RefillOnlineTicketAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (!rules.SendsDailyTicket || !sessions.IsInWorld(session)) return false;
        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false)) return false;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return false;
        var day = days.PeriodDay(now);
        if (await progress.HasReceivedDailyTicketAsync(session.AccountId, day, ct).ConfigureAwait(false)) return false;
        var state = await ReadAsync(session.AccountId, season, ct).ConfigureAwait(false);

        await progress.SaveAsync(session.AccountId, season, state with { TicketDay = day }, ct).ConfigureAwait(false);
        await MailAsync(session, [rules.DailyTicket()], "宝石争夺战入场券",
            $"jewelry-battle-ticket:{session.AccountId.Value}:{day.DayNumber}", now, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<JewelryBattleAdmission> StartAsync(SelectedSessionIdentity session, uint difficulty,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.SupportsDifficulty(difficulty) || !await InSeriaRoomAsync(session, ct).ConfigureAwait(false))
            return new(JewelryBattleStartStatus.Unavailable);
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return new(JewelryBattleStartStatus.Unavailable);

        var account = session.AccountId;
        var day = days.PeriodDay(now);
        var state = await ReadAsync(account, season, ct).ConfigureAwait(false);
        var admission = rules.CheckAdmission(state, day, now, state.Run is { } active && sessions.IsInWorld(active.Session));
        if (admission != JewelryBattleStartStatus.Started)
            return new(admission, admission == JewelryBattleStartStatus.DailyLimit ? rules.View(state, day) : null);

        var held = await inventory.FindCarriedItemsAsync(session.CharacterId, rules.TicketItemId, ct).ConfigureAwait(false);
        if (rules.AdmissionCost(held, now) is not { } cost) return new(JewelryBattleStartStatus.MissingTicket);
        var debit = await materials.ConsumeAsync(session, [cost], ct).ConfigureAwait(false);
        if (!debit.Success) return new(JewelryBattleStartStatus.MissingTicket);

        var next = rules.Admit(state, day, new(Guid.NewGuid(), session, now, 0));
        await progress.SaveAsync(account, season, next, ct).ConfigureAwait(false);
        return new(JewelryBattleStartStatus.Started, rules.View(next, day), debit.Debits.Single());
    }

    public async ValueTask<JewelryBattleResult> ReportAsync(SelectedSessionIdentity session, uint finish, uint partial, uint total,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.SupportsReport(finish)) return JewelryBattleResult.NoProjection;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        // Disabling the entry does not take back an admission that already spent a ticket.
        var season = (await configuration.ConfigurationAsync(JewelryBattleEvent.Definition.EventId, ct).ConfigureAwait(false))?.SeasonId;
        if (season is null) return JewelryBattleResult.NoProjection;
        var state = await ReadAsync(session.AccountId, season, ct).ConfigureAwait(false);
        if (state.Run is not { } run || run.Session != session) return JewelryBattleResult.NoProjection;

        var day = days.PeriodDay(now);
        if (!rules.AcceptScore(run, now, finish, partial, total)
            || !await InSeriaRoomAsync(session, ct).ConfigureAwait(false))
        {
            await progress.SaveAsync(session.AccountId, season, state with { Run = null }, ct).ConfigureAwait(false);
            return new(rules.View(state, day) with { ResetRun = true }, null);
        }
        if (rules.IsProgressReport(finish))
        {
            if (total != run.Score)
                await progress.SaveAsync(session.AccountId, season, state with { Run = run with { Score = total } }, ct).ConfigureAwait(false);
            return JewelryBattleResult.NoProjection;
        }

        var (next, awards, coins) = rules.Settle(state, total);
        await progress.SaveAsync(session.AccountId, season, next, ct).ConfigureAwait(false);
        if (awards.Count > 0)
            await MailAsync(session, awards, "宝石争夺战奖励", $"jewelry-battle-round:{run.Id:N}", now, ct).ConfigureAwait(false);
        return new(rules.View(next, day), total, coins);
    }

    private ValueTask<bool> InSeriaRoomAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        sessions.IsInWorld(session) ? IsSeriaRoomAsync(session, ct) : ValueTask.FromResult(false);

    private async ValueTask<bool> IsSeriaRoomAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        rules.AllowsPlayAt(await places.PlaceAsync(session.CharacterId, ct).ConfigureAwait(false));

    private async ValueTask<string?> OpenSeasonAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false)
            ? (await configuration.ConfigurationAsync(JewelryBattleEvent.Definition.EventId, ct).ConfigureAwait(false))?.SeasonId
            : null;

    private async ValueTask<JewelryBattleProgress> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        await progress.ReadAsync(account, season, ct).ConfigureAwait(false) ?? new();

    private ValueTask<ItemDeliveryReceipt> MailAsync(SelectedSessionIdentity session, IReadOnlyList<ItemDeliveryGrant> items,
        string title, string key, DateTimeOffset now, CancellationToken ct) =>
        delivery.GrantByMailAsync(session.AccountId, session.CharacterId, items, title, ct, rules.MailOptions(key, now));
}
