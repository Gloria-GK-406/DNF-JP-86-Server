using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleDomainService(IEventManagementDomainService events, IEventPersistence configuration,
    IJewelryBattlePersistence progress, IDailyResetRuleService days, ISelectedSessionDomainService sessions,
    ICharacterItemUseDomainService places, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IMaterialConsumptionRuleService materialRules,
    IItemDeliveryDomainService delivery, JewelryBattleOptions options, TimeProvider clock) : IJewelryBattleDomainService
{
    public async ValueTask<JewelryBattleView?> ViewAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return null;
        return View(await ReadAsync(account, season, ct).ConfigureAwait(false), days.PeriodDay(now));
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now,
        CancellationToken ct) => npcId != JewelryBattleRules.NpcId
        || await InSeriaRoomAsync(session, ct).ConfigureAwait(false)
            && await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false);

    public async ValueTask<bool> RefillOnlineTicketAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        if (!options.DailyTicketMail || !sessions.IsInWorld(session)) return false;
        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false)) return false;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return false;
        var day = days.PeriodDay(now);
        if (await progress.HasReceivedDailyTicketAsync(session.AccountId, day, ct).ConfigureAwait(false)) return false;
        var state = await ReadAsync(session.AccountId, season, ct).ConfigureAwait(false);

        await progress.SaveAsync(session.AccountId, season, state with { TicketDay = day }, ct).ConfigureAwait(false);
        await MailAsync(session, [new(JewelryBattleRules.Ticket, 1)], "宝石争夺战入场券",
            $"jewelry-battle-ticket:{session.AccountId.Value}:{day.DayNumber}", now, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<JewelryBattleAdmission> StartAsync(SelectedSessionIdentity session, uint difficulty,
        DateTimeOffset now, CancellationToken ct)
    {
        if (difficulty > 2 || !await InSeriaRoomAsync(session, ct).ConfigureAwait(false))
            return new(JewelryBattleStartStatus.Unavailable);
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        var season = await OpenSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return new(JewelryBattleStartStatus.Unavailable);

        var account = session.AccountId;
        var day = days.PeriodDay(now);
        var state = await ReadAsync(account, season, ct).ConfigureAwait(false);
        if (state.Run is { } active && now - active.StartedAt <= JewelryBattleRules.ReportWindow
            && sessions.IsInWorld(active.Session))
            return new(JewelryBattleStartStatus.Unavailable);
        var used = Used(state, day);
        if (used >= JewelryBattleRules.DailyLimit)
            return new(JewelryBattleStartStatus.DailyLimit, View(state, day));

        var held = await inventory.FindCarriedItemsAsync(session.CharacterId, JewelryBattleRules.Ticket, ct).ConfigureAwait(false);
        var ticket = held?.FirstOrDefault(item => item.BusinessSlot is not null
            && !item.Snapshot.Lifetime.IsExpired(now) && materialRules.IsConsumable(item, JewelryBattleRules.Ticket));
        if (ticket?.BusinessSlot is not { } slot) return new(JewelryBattleStartStatus.MissingTicket);
        var debit = await materials.ConsumeAsync(session, [new(slot, JewelryBattleRules.Ticket, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return new(JewelryBattleStartStatus.MissingTicket);

        var next = state with { AdmissionDay = day, UsedToday = used + 1, Run = new(Guid.NewGuid(), session, now, 0) };
        await progress.SaveAsync(account, season, next, ct).ConfigureAwait(false);
        return new(JewelryBattleStartStatus.Started, View(next, day), debit.Debits.Single());
    }

    public async ValueTask<JewelryBattleResult> ReportAsync(SelectedSessionIdentity session, uint finish, uint partial, uint total,
        DateTimeOffset now, CancellationToken ct)
    {
        if (finish > 1) return JewelryBattleResult.NoProjection;
        await configuration.AcquireWriteAsync(ct).ConfigureAwait(false);
        // Disabling the entry does not take back an admission that already spent a ticket.
        var season = (await configuration.ConfigurationAsync(JewelryBattleEvent.Definition.EventId, ct).ConfigureAwait(false))?.SeasonId;
        if (season is null) return JewelryBattleResult.NoProjection;
        var state = await ReadAsync(session.AccountId, season, ct).ConfigureAwait(false);
        if (state.Run is not { } run || run.Session != session) return JewelryBattleResult.NoProjection;

        var day = days.PeriodDay(now);
        var elapsed = now - run.StartedAt;
        if (!JewelryBattleRules.AcceptScore(run, elapsed, partial, total)
            || finish == 1 && elapsed < JewelryBattleRules.Countdown
            || !await InSeriaRoomAsync(session, ct).ConfigureAwait(false))
        {
            await progress.SaveAsync(session.AccountId, season, state with { Run = null }, ct).ConfigureAwait(false);
            return new(View(state, day) with { ResetRun = true }, null);
        }
        if (finish == 0)
        {
            if (total != run.Score)
                await progress.SaveAsync(session.AccountId, season, state with { Run = run with { Score = total } }, ct).ConfigureAwait(false);
            return JewelryBattleResult.NoProjection;
        }

        var next = state with { Run = null, Completed = checked(state.Completed + 1) };
        await progress.SaveAsync(session.AccountId, season, next, ct).ConfigureAwait(false);
        var coins = options.RewardsEnabled ? JewelryBattleRules.CoinCount(total) : 0;
        var milestone = options.RewardsEnabled ? JewelryBattleRules.MilestoneItem(next.Completed) : 0;
        if (coins > 0 || milestone > 0)
        {
            var awards = new List<ItemDeliveryGrant>(2);
            if (coins > 0) awards.Add(new(JewelryBattleRules.Coin, coins));
            if (milestone > 0) awards.Add(new(milestone, 1));
            await MailAsync(session, awards, "宝石争夺战奖励", $"jewelry-battle-round:{run.Id:N}", now, ct).ConfigureAwait(false);
        }
        return new(View(next, day), total, coins);
    }

    private ValueTask<bool> InSeriaRoomAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        sessions.IsInWorld(session) ? IsSeriaRoomAsync(session, ct) : ValueTask.FromResult(false);

    private async ValueTask<bool> IsSeriaRoomAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await places.PlaceAsync(session.CharacterId, ct).ConfigureAwait(false) == ItemUsePlace.SeriaRoom;

    private async ValueTask<string?> OpenSeasonAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<JewelryBattleEvent>(now, ct).ConfigureAwait(false)
            ? (await configuration.ConfigurationAsync(JewelryBattleEvent.Definition.EventId, ct).ConfigureAwait(false))?.SeasonId
            : null;

    private async ValueTask<JewelryBattleProgress> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        await progress.ReadAsync(account, season, ct).ConfigureAwait(false) ?? new();

    private static int Used(JewelryBattleProgress state, DateOnly day) => state.AdmissionDay == day ? state.UsedToday : 0;

    private static JewelryBattleView View(JewelryBattleProgress state, DateOnly day) => new(state.Completed, Used(state, day));

    private ValueTask<ItemDeliveryReceipt> MailAsync(SelectedSessionIdentity session, IReadOnlyList<ItemDeliveryGrant> items,
        string title, string key, DateTimeOffset now, CancellationToken ct) =>
        delivery.GrantByMailAsync(session.AccountId, session.CharacterId, items, title, ct,
            new(null, key) { MailExpiresAt = now.AddDays(15) });
}
