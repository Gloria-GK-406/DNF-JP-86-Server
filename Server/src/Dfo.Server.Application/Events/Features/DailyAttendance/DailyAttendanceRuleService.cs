using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class DailyAttendanceRuleService(IDailyAttendanceDefinitionSource source, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons)
{
    private const int MinimumLevel = 17;
    private const int MaximumDays = 28;

    internal uint ClientClearTarget => DailyAttendanceRule.RequiredClears;
    internal bool MeetsMinimumLevel(int level) => level >= MinimumLevel;

    internal async ValueTask<bool> IsRecommendedAsync(int dungeon, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeon, ct) is { } definition && DungeonRecommendation.IsRecommended(definition, level);

    internal async ValueTask<(DailyAttendanceRule? Rule, JsonElement? Snapshot, string? Error)> ReadAsync(
        JsonElement? frozen, CancellationToken ct)
    {
        try
        {
            var definition = await source.ReadAsync(ct);
            if (!definition.DailyRewards.Select(reward => reward.AttendanceNo).SequenceEqual(Enumerable.Range(0, MaximumDays))
                || !definition.CumulativeRewards.Select(reward => reward.AttendanceNo).SequenceEqual(new[] { 5, 15, 20 }))
                throw new InvalidDataException("随时出席需要 28 个日奖位，以及 5、15、20 天累计奖励。");

            var rewards = definition.DailyRewards.Concat(definition.CumulativeRewards).ToArray();
            if (rewards.Any(reward => reward.ItemId <= 0 || reward.Count <= 0))
                throw new InvalidDataException("随时出席包含无效的奖励或数量。");
            foreach (var itemId in rewards.Select(reward => reward.ItemId).Distinct())
            {
                var placement = await items.PlacementForAsync(itemId, ct);
                if (placement?.WorldClass != ItemWorldClass.Interchangeable)
                    throw new InvalidDataException($"随时出席奖励 {itemId} 不是可邮寄的堆叠物品。");
            }

            var snapshot = JsonSerializer.SerializeToElement(definition);
            if (frozen is { } saved && saved.GetRawText() != snapshot.GetRawText())
                return (null, null, "本期随时出席奖表已改变，请恢复原规则或创建新期次。");
            return (new([.. definition.DailyRewards], [.. definition.CumulativeRewards]), snapshot, null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return (null, null, error.Message);
        }
    }
}

internal sealed record DailyAttendanceRule(ImmutableArray<AttendanceReward> DailyRewards,
    ImmutableArray<AttendanceReward> CumulativeRewards)
{
    internal const int RequiredClears = 2;

    internal DailyAttendanceClearDecision OnClear(DailyAttendanceProgress current)
    {
        if (current.AttendedDays >= DailyRewards.Length) return default;
        // A qualifying run still needs a deduplication receipt after today's reward;
        // otherwise a replay after the day boundary could qualify again.
        if (current.AttendedToday) return new(ConsumeRun: true, Day: null);

        var clears = current.RecommendedClears + 1;
        var reward = clears >= RequiredClears ? DailyRewards[current.AttendedDays] : null;
        return new(ConsumeRun: true, Day: new(clears, reward));
    }

    internal DailyAttendanceState Project(DailyAttendanceProgress current) =>
        new(current.AttendedDays, current.RecommendedClears, [.. CumulativeRewards.Select((reward, stage) => Step(current, reward, stage))]);

    internal DailyAttendanceClaim? NextClaim(DailyAttendanceProgress current)
    {
        for (var stage = 0; stage < CumulativeRewards.Length; stage++)
        {
            var reward = CumulativeRewards[stage];
            if (Step(current, reward, stage) == DailyAttendanceRewardState.Available)
                return new(stage, reward);
        }
        return null;
    }

    private static DailyAttendanceRewardState Step(DailyAttendanceProgress current, AttendanceReward reward, int stage) =>
        current.HasClaimed(stage) ? DailyAttendanceRewardState.Claimed :
        current.AttendedDays >= reward.AttendanceNo ? DailyAttendanceRewardState.Available : DailyAttendanceRewardState.Locked;
}

internal readonly record struct DailyAttendanceClearDecision(bool ConsumeRun, DailyAttendanceDayUpdate? Day);
internal readonly record struct DailyAttendanceDayUpdate(int RecommendedClears, AttendanceReward? Reward)
{
    internal bool Attended => Reward is not null;
}
internal readonly record struct DailyAttendanceClaim(int Stage, AttendanceReward Reward);
