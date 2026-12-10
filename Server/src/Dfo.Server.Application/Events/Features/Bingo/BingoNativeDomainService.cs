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

internal sealed record BingoNativeSettings(bool Enabled);

internal static class BingoNativeRules
{
    public const int NumberBandWidth = 10;
    public const int ResetClears = 100;
    public static int Week(DateOnly day) => day.DayNumber - (((int)day.DayOfWeek + 4) % 7);

    public static int Lines(byte[] marks)
    {
        const int width = BingoNativeContent.Width;
        var lines = 0;
        for (var i = 0; i < width; i++)
        {
            var horizontal = true;
            var vertical = true;
            for (var j = 0; j < width; j++)
            {
                horizontal &= marks[i * width + j] != 0;
                vertical &= marks[j * width + i] != 0;
            }
            lines += (horizontal ? 1 : 0) + (vertical ? 1 : 0);
        }
        if (Enumerable.Range(0, width).All(i => marks[i * width + i] != 0)) lines++;
        if (Enumerable.Range(0, width).All(i => marks[i * width + width - 1 - i] != 0)) lines++;
        return lines;
    }
}

internal sealed class BingoNativeDomainService(BingoNativeSettings settings, IBingoNativeDefinitionSource content,
    IBingoNativePersistence persistence, IEventPersistence events, IEventPeriodRuleService periods,
    IDailyResetRuleService days, ICharacterBusinessInventoryDomainService inventory, IOpeningInventoryDomainService opening,
    IItemDeliveryDomainService delivery, ITownAreaDomainService town, ICharacterActivityAdmission admission, TimeProvider clock)
    : IBingoNativeDomainService
{
    private const int Cells = BingoNativeContent.CellCount;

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
            || await content.ReadAsync(ct).ConfigureAwait(false) is not { } definition)
            return new(BingoNativeStatus.Unavailable);
        if (action == BingoNativeAction.Open)
        {
            if (operand >= BingoNativeContent.BoxBands) return new(BingoNativeStatus.NoBox);
            var itemId = BingoNativeContent.FirstBoxItemId + (int)operand;
            var item = (await inventory.FindCarriedItemsAsync(player.CharacterId, itemId, ct).ConfigureAwait(false))
                ?.FirstOrDefault(item => IsUsableBox(item, at));
            return item?.BusinessSlot is { } slot
                ? await OpenAsync(player, config, definition, slot, item, at, footprint, ct).ConfigureAwait(false)
                : new(BingoNativeStatus.NoBox);
        }

        var day = days.PeriodDay(at);
        var state = await LoadAsync(player.AccountId, config.SeasonId, day, ct).ConfigureAwait(false);
        var before = state;
        switch (action)
        {
            case BingoNativeAction.Quiz:
                if (state.Marks[BingoNativeContent.Center] != 0 || RoundComplete(state))
                    return new(BingoNativeStatus.AlreadyDone);
                if (operand != definition.Answers[(byte)day.Day]) return new(BingoNativeStatus.WrongAnswer);
                var quiz = (byte[])state.Marks.Clone();
                quiz[BingoNativeContent.Center] = 1;
                state = state with { Marks = quiz };
                break;
            case BingoNativeAction.Claim:
            case BingoNativeAction.ClaimCompleted:
                var rewardThrough = Math.Min(BingoNativeRules.Lines(state.Marks), BingoNativeContent.RewardStages);
                if (rewardThrough == 0
                    || action == BingoNativeAction.ClaimCompleted && rewardThrough < BingoNativeContent.RewardStages)
                    return new(BingoNativeStatus.NotEarned);
                if (rewardThrough <= state.ClaimedThrough) return new(BingoNativeStatus.AlreadyDone);
                for (var stage = state.ClaimedThrough + 1; stage <= rewardThrough; stage++)
                {
                    var reward = definition.Rewards[stage - 1];
                    var key = $"bingo-native:{config.SeasonId}:{player.AccountId.Value}:{BingoNativeRules.Week(day)}:{(state.ResetUsed ? 1 : 0)}:{stage}";
                    var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId,
                        [new(reward.ItemId, reward.Count)], "数字揭秘赢好礼奖励", ct,
                        new(MailDeliveryKey: key) { MailExpiresAt = at.AddDays(15) })
                        .ConfigureAwait(false);
                    if (receipt.MailIds.Count != 1) throw new InvalidDataException("Bingo reward mail was not delivered.");
                }
                state = state with { ClaimedThrough = rewardThrough };
                break;
            case BingoNativeAction.Reset:
                if (state.ResetUsed || state.Clears < BingoNativeRules.ResetClears)
                    return new(BingoNativeStatus.ResetUnavailable);
                state = state with
                {
                    BoardKey = (byte)(state.BoardKey % 31 + 1),
                    Marks = new byte[Cells],
                    ResetUsed = true,
                    ClaimedThrough = 0,
                };
                break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
        await persistence.SaveAsync(player.AccountId, config.SeasonId, BingoNativeRules.Week(day), state, ct)
            .ConfigureAwait(false);
        var view = await BuildViewAsync(player.CharacterId, state, at, ct).ConfigureAwait(false);
        return new(BingoNativeStatus.Ok, view, CompletionStart: action == BingoNativeAction.Quiz
            ? CompletionStart(before, view) : null);
    }

    public async ValueTask<ItemUseApplication?> TryOpenBoxAsync(SelectedSessionIdentity player, BusinessSlot slot,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (!BingoNativeContent.IsBox(item.ItemId))
            return null;
        var at = clock.GetUtcNow();
        if (!CanPlay(player) || !IsUsableBox(item, at))
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { } config
            || await content.ReadAsync(ct).ConfigureAwait(false) is not { } definition)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);

        var opened = await OpenAsync(player, config, definition, slot, item, at, footprint, ct).ConfigureAwait(false);
        if (opened.Status != BingoNativeStatus.Ok)
            return new(ItemUsability.PlaceNotAllowed, item.ItemId, item.Count);
        return new(ItemUsability.Allowed, item.ItemId, item.Count - 1) { BingoNative = opened };
    }

    internal async ValueTask RecordClearAsync(AccountId account, EventConfiguration config,
        DateTimeOffset at, CancellationToken ct)
    {
        if (await content.ReadAsync(ct).ConfigureAwait(false) is null) return;
        var day = days.PeriodDay(at);
        var state = await LoadAsync(account, config.SeasonId, day, ct).ConfigureAwait(false);
        if (!state.ResetUsed && state.Clears < BingoNativeRules.ResetClears)
            await persistence.SaveAsync(account, config.SeasonId, BingoNativeRules.Week(day),
                state with { Clears = state.Clears + 1 }, ct).ConfigureAwait(false);
    }

    private async ValueTask<BingoNativeResult> OpenAsync(SelectedSessionIdentity player, EventConfiguration config,
        BingoNativeContent definition, BusinessSlot slot, ItemReference item, DateTimeOffset at,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        // The item and account board are settled in the caller's one write work unit.
        var day = days.PeriodDay(at);
        var state = await LoadAsync(player.AccountId, config.SeasonId, day, ct).ConfigureAwait(false);
        // The native board freezes at eight lines. Late clicks must not spend boxes or reset the
        // client's completion animation with a new snapshot.
        if (RoundComplete(state)) return new(BingoNativeStatus.AlreadyDone);
        var band = item.ItemId - BingoNativeContent.FirstBoxItemId;
        var drawn = (byte)(band * BingoNativeRules.NumberBandWidth + Random.Shared.Next(1, BingoNativeRules.NumberBandWidth + 1));
        var board = definition.Boards[state.BoardKey];
        var marks = (byte[])state.Marks.Clone();
        for (var index = 0; index < board.Length; index++)
            if (board[index] == drawn) marks[index] = 1;
        var debit = await opening.ApplyAsync(player, [new ConsumeFromContainerEffect(slot, item.ItemId, 1)], at, footprint, ct)
            .ConfigureAwait(false);
        var before = state;
        state = state with { Marks = marks };
        await persistence.SaveAsync(player.AccountId, config.SeasonId, BingoNativeRules.Week(day), state, ct)
            .ConfigureAwait(false);
        var view = await BuildViewAsync(player.CharacterId, state, at, ct).ConfigureAwait(false);
        return new(BingoNativeStatus.Ok, view, drawn, debit.Inventory, CompletionStart(before, view));
    }

    private static BingoNativeCompletionStart? CompletionStart(BingoNativeProgress before, BingoNativeView after)
    {
        if (!after.RewardPending) return null;
        var beforeLines = BingoNativeRules.Lines(before.Marks);
        return beforeLines < BingoNativeContent.RewardStages ? new(before, beforeLines) : null;
    }

    private static bool RoundComplete(BingoNativeProgress state) =>
        BingoNativeRules.Lines(state.Marks) >= BingoNativeContent.RewardStages;

    private async ValueTask<BingoNativeView> BuildViewAsync(CharacterId character, BingoNativeProgress state,
        DateTimeOffset at, CancellationToken ct)
    {
        var counts = new ushort[BingoNativeContent.BoxBands];
        for (var band = 0; band < counts.Length; band++)
        {
            var items = await inventory.FindCarriedItemsAsync(character, BingoNativeContent.FirstBoxItemId + band, ct)
                .ConfigureAwait(false);
            counts[band] = (ushort)Math.Min(ushort.MaxValue,
                items?.Where(item => IsUsableBox(item, at)).Sum(item => (long)item.Count) ?? 0);
        }
        return new(state, counts, BingoNativeRules.Lines(state.Marks), BingoNativeRules.ResetClears,
            !state.ResetUsed && state.Clears >= BingoNativeRules.ResetClears ? (byte)1 : (byte)0);
    }

    private async ValueTask<BingoNativeProgress> LoadAsync(AccountId account, string season, DateOnly day, CancellationToken ct)
    {
        var progress = await persistence.ReadAsync(account, season, BingoNativeRules.Week(day), ct).ConfigureAwait(false);
        return progress switch
        {
            null => new((byte)day.Day, new byte[Cells], day.DayNumber, 0, 0, false, 0),
            { } current when current.Day == day.DayNumber => current,
            { } old => old with { Day = day.DayNumber, Awarded = 0 },
        };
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
        return config is not null && periods.IsActive(config, at) && await content.ReadAsync(ct).ConfigureAwait(false) is not null
            ? config : null;
    }
}
