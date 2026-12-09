using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class SlotMachineDomainService(IEventPersistence events, IEventManagementDomainService management,
    ISlotMachinePersistence store, IDailyResetRuleService reset, TimeProvider clock, ILotteryRandomSource random,
    IItemDeliveryDomainService delivery, ISelectedSessionDomainService sessions, IChannelEntryDomainService channels,
    ICharacterActivityAdmission admission, IDungeonDefinitionSource dungeons) : ISlotMachineDomainService
{
    public async ValueTask<SlotMachineView?> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (account.Value <= 0 || await ActiveAsync(at, ct).ConfigureAwait(false) is not { } active) return null;
        var day = reset.PeriodDay(at);
        var state = await store.ReadAsync(account, active.Configuration.SeasonId, day, ct).ConfigureAwait(false);
        return View(active.Rules, day, state);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level,
        DateTimeOffset at, CancellationToken ct)
    {
        if (runId == Guid.Empty || await ActiveAsync(at, ct).ConfigureAwait(false) is null
            || await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, level)) return false;

        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } active) return false;
        var season = active.Configuration.SeasonId;
        var day = reset.PeriodDay(at);
        var state = await store.ReadAsync(account, season, day, ct).ConfigureAwait(false) ?? new(0, null);
        if (state.RecommendedClears >= SlotMachineRules.RecommendedClearLimit
            || !await events.TryRecordConsumedRunAsync(SlotMachineActivity.EventId, season, account, runId, ct)
                .ConfigureAwait(false)) return false;

        await store.SaveAsync(account, season, day, state with { RecommendedClears = state.RecommendedClears + 1 }, ct)
            .ConfigureAwait(false);
        return true;
    }

    public async ValueTask<SlotMachineResult> PlayAsync(SelectedSessionIdentity session, SlotMachineAction action, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)) return new(SlotMachineStatus.UnavailableHere);
        var channel = await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false);
        if (channel.Kind != ChannelEntryKind.General || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(SlotMachineStatus.UnavailableHere);

        if (action is SlotMachineAction.Status or SlotMachineAction.OpenWindow)
        {
            var status = await ReadAsync(session.AccountId, clock.GetUtcNow(), ct).ConfigureAwait(false);
            if (status is null) return new(SlotMachineStatus.Closed);
            if (action == SlotMachineAction.Status) return new(SlotMachineStatus.Open, status);
            return new(status.Remaining > 0 ? SlotMachineStatus.Ready : SlotMachineStatus.NoRounds, status);
        }

        // Serialize both account progress and period changes before choosing the current game day.
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var at = clock.GetUtcNow();
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } active) return new(SlotMachineStatus.Closed);

        var account = session.AccountId;
        var season = active.Configuration.SeasonId;
        var day = reset.PeriodDay(at);
        var state = await store.ReadAsync(account, season, day, ct).ConfigureAwait(false) ?? new(0, null);
        var view = View(active.Rules, day, state);
        if (action == SlotMachineAction.Start)
        {
            if (state.Pending is not null) return new(SlotMachineStatus.Ready, view);
            if (view.Remaining == 0) return new(SlotMachineStatus.NoRounds, view);
            state = state with { Pending = active.Rules.Spin(random) };
            await store.SaveAsync(account, season, day, state, ct).ConfigureAwait(false);
            return new(SlotMachineStatus.Ready, View(active.Rules, day, state));
        }

        if (action == SlotMachineAction.Execute && view.Remaining == 0)
            return new(SlotMachineStatus.NoRounds, view);
        if (action != SlotMachineAction.Execute && (action != SlotMachineAction.Stop || state.Pending is null))
            return new(SlotMachineStatus.NoPendingRound, view);

        var reels = state.Pending ?? active.Rules.Spin(random);
        var payout = active.Rules.Payout(reels);
        var ordinal = state.Settled + 1;
        if (payout.ItemId > 0)
        {
            var key = FormattableString.Invariant($"slot-machine:{season}:{account.Value}:{day.DayNumber}:{ordinal}");
            var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(payout.ItemId, payout.Count)],
                active.Configuration.Title, ct, new(MailDeliveryKey: key)).ConfigureAwait(false);
            if (receipt.MailedCount != payout.Count || receipt.MailIds.Count != 1)
                throw new InvalidDataException("Slot machine payout was not delivered in one mail.");
        }

        state = state with { Settled = ordinal, Pending = null };
        await store.SaveAsync(account, season, day, state, ct).ConfigureAwait(false);
        return new(SlotMachineStatus.Settled, View(active.Rules, day, state), payout);
    }

    private async ValueTask<(EventConfiguration Configuration, SlotMachineRules Rules)?> ActiveAsync(
        DateTimeOffset at, CancellationToken ct)
    {
        if (!await management.IsOpenAsync<SlotMachineEvent>(at, ct).ConfigureAwait(false)) return null;
        var configuration = await events.ConfigurationAsync(SlotMachineEvent.Definition.EventId, ct).ConfigureAwait(false);
        return configuration is not null && SlotMachineEvent.FrozenRules(configuration) is { IsValid: true } rules
            ? (configuration, rules) : null;
    }

    private static SlotMachineView View(SlotMachineRules rules, DateOnly day, SlotMachineDay? state) =>
        new(rules.RoundsOn(day, state?.RecommendedClears ?? 0), state?.Settled ?? 0, state?.Pending is not null,
            state?.RecommendedClears ?? 0);
}
