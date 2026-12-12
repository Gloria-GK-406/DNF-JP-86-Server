using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed record BingoNativeStageReward(int Stage, BingoNativeReward Reward);

internal sealed record BingoNativePlayDecision(BingoNativeStatus Status, BingoNativeProgress? Progress = null,
    IReadOnlyList<BingoNativeStageReward>? Rewards = null);

internal sealed class BingoNativeRuleService(IBingoNativeDefinitionSource source,
    IStackableActionDefinitionSource actions, IItemPlacementRuleService placement)
{
    /// <summary>The stackable action of a box; its one operand is the highest number the box can draw.</summary>
    internal const string BoxAction = "[bingo]";

    internal IReadOnlyList<int> BoxItemIds { get; } =
        Array.AsReadOnly(Enumerable.Range(BingoNativeContent.FirstBoxItemId, BingoNativeContent.BoxBands).ToArray());

    internal int? BoxItemFor(uint band) => band < BoxItemIds.Count ? BoxItemIds[(int)band] : null;
    internal bool IsBox(int itemId) => BingoNativeContent.IsBox(itemId);
    internal int WeekOf(DateOnly day) => BingoNativeRules.Week(day);

    internal BingoNativeProgress ForDay(BingoNativeProgress? saved, DateOnly day) => saved switch
    {
        null => new((byte)day.Day, new byte[BingoNativeContent.CellCount], day.DayNumber, 0, 0, false, 0),
        { } current when current.Day == day.DayNumber => current,
        { } old => old with { Day = day.DayNumber, Awarded = 0 },
    };

    internal BingoNativeProgress? CountClear(BingoNativeProgress state) =>
        !state.ResetUsed && state.Clears < BingoNativeRules.ResetClears ? state with { Clears = state.Clears + 1 } : null;

    internal BingoNativeView BuildView(BingoNativeProgress state, ushort[] boxCounts) =>
        new(state, boxCounts, BingoNativeRules.Lines(state.Marks), BingoNativeRules.ResetClears,
            BingoNativeRules.CanReset(state) ? (byte)1 : (byte)0);

    internal BingoNativeCompletionStart? CompletionStart(BingoNativeProgress before, BingoNativeView after)
    {
        if (!after.RewardPending) return null;
        var beforeLines = BingoNativeRules.Lines(before.Marks);
        return beforeLines < BingoNativeContent.RewardStages ? new(before, beforeLines) : null;
    }

    public async ValueTask<bool> HasBoardAsync(CancellationToken ct) =>
        await source.ReadAsync(ct).ConfigureAwait(false) is not null;

    public async ValueTask<BingoNativeRoundRules?> ReadRoundAsync(CancellationToken ct) =>
        await source.ReadAsync(ct).ConfigureAwait(false) is { } definition ? new(definition) : null;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(CancellationToken ct)
    {
        // The event list describes every event, so an unreadable archive must report this one unavailable, not fail.
        try
        {
            if (await source.ReadAsync(ct).ConfigureAwait(false) is not { } definition)
                return new("PVF is missing the native Bingo board or reward table.");
            for (var band = 0; band < BingoNativeContent.BoxBands; band++)
                if (await actions.GetAsync(BoxItemIds[band], ct).ConfigureAwait(false)
                    is not { Action: BoxAction, IsReadable: true, ActionOperands: [var maximum] }
                    || maximum != (band + 1) * BingoNativeRules.NumberBandWidth)
                    return new("PVF is missing a native Bingo cube.");
            foreach (var itemId in definition.Rewards.Select(reward => reward.ItemId).Distinct())
                if (await placement.PlacementForAsync(itemId, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: not (BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot) })
                    return new($"PVF is missing native Bingo reward item {itemId}.");
            return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"Cannot read the native Bingo PVF content: {error.Message}");
        }
    }
}

internal sealed class BingoNativeRoundRules(BingoNativeContent definition)
{
    internal BingoNativePlayDecision Play(BingoNativeProgress state, BingoNativeAction action, DateOnly day, uint operand) =>
        action switch
        {
            BingoNativeAction.Quiz => SolveQuiz(state, day, operand),
            BingoNativeAction.Claim => Claim(state),
            BingoNativeAction.Reset => BingoNativeRules.CanReset(state)
                ? new(BingoNativeStatus.Ok, state with
                {
                    BoardKey = (byte)(state.BoardKey % definition.Boards.Count + 1),
                    Marks = new byte[BingoNativeContent.CellCount],
                    ResetUsed = true,
                    ClaimedThrough = 0,
                })
                : new(BingoNativeStatus.ResetUnavailable),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    internal (BingoNativeProgress Progress, byte Drawn)? OpenBox(BingoNativeProgress state, int itemId, Func<int, int, int> draw)
    {
        if (BingoNativeRules.RoundComplete(state)) return null;
        const int width = BingoNativeRules.NumberBandWidth;
        var band = itemId - BingoNativeContent.FirstBoxItemId;
        var drawn = (byte)(band * width + draw(1, width + 1));
        var board = definition.Boards[state.BoardKey];
        var marks = (byte[])state.Marks.Clone();
        for (var index = 0; index < board.Length; index++)
            if (board[index] == drawn) marks[index] = 1;
        return (state with { Marks = marks }, drawn);
    }

    private BingoNativePlayDecision SolveQuiz(BingoNativeProgress state, DateOnly day, uint answer)
    {
        if (state.Marks[BingoNativeContent.Center] != 0 || BingoNativeRules.RoundComplete(state))
            return new(BingoNativeStatus.AlreadyDone);
        if (answer != definition.Answers[(byte)day.Day]) return new(BingoNativeStatus.WrongAnswer);
        var marks = (byte[])state.Marks.Clone();
        marks[BingoNativeContent.Center] = 1;
        return new(BingoNativeStatus.Ok, state with { Marks = marks });
    }

    private BingoNativePlayDecision Claim(BingoNativeProgress state)
    {
        var rewardThrough = Math.Min(BingoNativeRules.Lines(state.Marks), BingoNativeContent.RewardStages);
        if (rewardThrough == 0)
            return new(BingoNativeStatus.NotEarned);
        if (rewardThrough <= state.ClaimedThrough) return new(BingoNativeStatus.AlreadyDone);
        var grants = Enumerable.Range(state.ClaimedThrough + 1, rewardThrough - state.ClaimedThrough)
            .Select(stage => new BingoNativeStageReward(stage, definition.Rewards[stage - 1])).ToArray();
        return new(BingoNativeStatus.Ok, state with { ClaimedThrough = rewardThrough }, grants);
    }
}

internal static class BingoNativeRules
{
    public const int NumberBandWidth = 10;
    public const ushort ResetClears = 100;

    public static int Week(DateOnly day) => day.DayNumber - (((int)day.DayOfWeek + 4) % 7);
    public static bool CanReset(BingoNativeProgress state) => !state.ResetUsed && state.Clears >= ResetClears;
    public static bool RoundComplete(BingoNativeProgress state) => Lines(state.Marks) >= BingoNativeContent.RewardStages;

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
