using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoNativeDomainService(BingoNativeSettings settings, BingoNativeRuleService rules,
    IBingoNativePersistence persistence, IEventPersistence events, IEventPeriodRuleService periods,
    IDailyResetRuleService days, ICharacterBusinessInventoryDomainService inventory, IOpeningInventoryDomainService opening,
    IItemDeliveryDomainService delivery, ITownAreaDomainService town, ICharacterActivityAdmission admission, TimeProvider clock)
    : IBingoNativeDomainService
{
    public async ValueTask<BingoNativeView?> ViewAsync(SelectedSessionIdentity player, DateTimeOffset at, CancellationToken ct)
    {
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } configuration) return null;
        var day = days.PeriodDay(at);
        return await BuildViewAsync(player.CharacterId,
            await LoadAsync(player.AccountId, configuration.SeasonId, day, ct).ConfigureAwait(false), at, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<BingoNativeResult> PlayAsync(SelectedSessionIdentity player, BingoNativeAction action, uint operand,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        if (!CanPlay(player)) return new(BingoNativeStatus.Unavailable);
        footprint.DemandEffects(new(player.AccountId, player.CharacterId, player));
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } config
            || await rules.ReadRoundAsync(ct).ConfigureAwait(false) is not { } round)
            return new(BingoNativeStatus.Unavailable);
        if (action == BingoNativeAction.Open)
        {
            if (rules.BoxItemFor(operand) is not { } itemId) return new(BingoNativeStatus.NoBox);
            var item = (await inventory.FindCarriedItemsAsync(player.CharacterId, itemId, ct).ConfigureAwait(false))
                ?.FirstOrDefault(item => IsUsableBox(item, at));
            return item?.BusinessSlot is { } slot
                ? await OpenAsync(player, config, round, slot, item, at, footprint, ct).ConfigureAwait(false)
                : new(BingoNativeStatus.NoBox);
        }

        var day = days.PeriodDay(at);
        var week = rules.WeekOf(day);
        var before = await LoadAsync(player.AccountId, config.SeasonId, day, ct).ConfigureAwait(false);
        var decision = round.Play(before, action, day, operand);
        if (decision.Progress is not { } state) return new(decision.Status);

        foreach (var grant in decision.Rewards ?? [])
        {
            var reward = grant.Reward;
            var key = $"bingo-native:{config.SeasonId}:{player.AccountId.Value}:{week}:{(before.ResetUsed ? 1 : 0)}:{grant.Stage}";
            var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId,
                [new(reward.ItemId, reward.Count)], "数字揭秘赢好礼奖励", ct,
                new(MailDeliveryKey: key) { MailExpiresAt = at.AddDays(15) })
                .ConfigureAwait(false);
            if (receipt.MailIds.Count != 1) throw new InvalidDataException("Bingo reward mail was not delivered.");
        }
        await persistence.SaveAsync(player.AccountId, config.SeasonId, week, state, ct)
            .ConfigureAwait(false);
        var view = await BuildViewAsync(player.CharacterId, state, at, ct).ConfigureAwait(false);
        return new(BingoNativeStatus.Ok, view, CompletionStart: action == BingoNativeAction.Quiz
            ? rules.CompletionStart(before, view) : null);
    }

    public async ValueTask<ItemUseApplication?> TryOpenBoxAsync(SelectedSessionIdentity player, BusinessSlot slot,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (!rules.IsBox(item.ItemId))
            return null;
        var at = clock.GetUtcNow();
        if (!CanPlay(player) || !IsUsableBox(item, at))
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } config
            || await rules.ReadRoundAsync(ct).ConfigureAwait(false) is not { } round)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);

        var opened = await OpenAsync(player, config, round, slot, item, at, footprint, ct).ConfigureAwait(false);
        if (opened.Status != BingoNativeStatus.Ok)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        return new(ItemUsability.Allowed, item.ItemId, item.Count - 1) { Outcome = new BingoBoxOpened(opened) };
    }

    internal async ValueTask RecordClearAsync(AccountId account, EventConfiguration config,
        DateTimeOffset at, CancellationToken ct)
    {
        if (!await rules.HasBoardAsync(ct).ConfigureAwait(false)) return;
        var day = days.PeriodDay(at);
        var state = await LoadAsync(account, config.SeasonId, day, ct).ConfigureAwait(false);
        if (rules.CountClear(state) is { } progressed)
            await persistence.SaveAsync(account, config.SeasonId, rules.WeekOf(day), progressed, ct).ConfigureAwait(false);
    }

    private async ValueTask<BingoNativeResult> OpenAsync(SelectedSessionIdentity player, EventConfiguration config,
        BingoNativeRoundRules round, BusinessSlot slot, ItemReference item, DateTimeOffset at,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        // The item and account board are settled in the caller's one write work unit.
        var day = days.PeriodDay(at);
        var before = await LoadAsync(player.AccountId, config.SeasonId, day, ct).ConfigureAwait(false);
        // The native board freezes at eight lines. Late clicks must not spend boxes or reset the
        // client's completion animation with a new snapshot.
        if (round.OpenBox(before, item.ItemId, Random.Shared.Next) is not { } opened)
            return new(BingoNativeStatus.AlreadyDone);
        var debit = await opening.ApplyAsync(player, [new ConsumeFromContainerEffect(slot, item.ItemId, 1)], at, footprint, ct)
            .ConfigureAwait(false);
        await persistence.SaveAsync(player.AccountId, config.SeasonId, rules.WeekOf(day), opened.Progress, ct)
            .ConfigureAwait(false);
        var view = await BuildViewAsync(player.CharacterId, opened.Progress, at, ct).ConfigureAwait(false);
        return new(BingoNativeStatus.Ok, view, opened.Drawn, debit.Inventory, rules.CompletionStart(before, view));
    }

    private async ValueTask<BingoNativeView> BuildViewAsync(CharacterId character, BingoNativeProgress state,
        DateTimeOffset at, CancellationToken ct)
    {
        var itemIds = rules.BoxItemIds;
        var counts = new ushort[itemIds.Count];
        for (var band = 0; band < counts.Length; band++)
        {
            var items = await inventory.FindCarriedItemsAsync(character, itemIds[band], ct)
                .ConfigureAwait(false);
            counts[band] = (ushort)Math.Min(ushort.MaxValue,
                items?.Where(item => IsUsableBox(item, at)).Sum(item => (long)item.Count) ?? 0);
        }
        return rules.BuildView(state, counts);
    }

    private async ValueTask<BingoNativeProgress> LoadAsync(AccountId account, string season, DateOnly day, CancellationToken ct)
    {
        var progress = await persistence.ReadAsync(account, season, rules.WeekOf(day), ct).ConfigureAwait(false);
        return rules.ForDay(progress, day);
    }

    private bool CanPlay(SelectedSessionIdentity player) => settings.Enabled
        && town.Find(player.CharacterId)?.Session == player
        && admission.Conflict(ActivityAdmission.TownItemAction, player) is null;

    private static bool IsUsableBox(ItemReference item, DateTimeOffset at) =>
        item.IsPile && item.Count > 0 && !item.Snapshot.Lifetime.IsExpired(at) &&
        item.BusinessSlot is { } slot && slot.Space.IsCarriedItemSpace();

    private async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset at, CancellationToken ct)
    {
        if (!settings.Enabled) return null;
        var config = await events.ConfigurationAsync(BingoEvent.Definition.EventId, ct).ConfigureAwait(false);
        return config is not null && periods.IsActive(config, at) && await rules.HasBoardAsync(ct).ConfigureAwait(false)
            ? config : null;
    }
}
