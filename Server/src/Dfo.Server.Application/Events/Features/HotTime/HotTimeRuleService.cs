using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Events.Features.HotTime;

namespace Dfo.Server.Application.Events.Features.HotTime;

public sealed class HotTimeRuleService(IHotTimeNativeContentSource nativeContent)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly ImmutableArray<int> BuffIds = [.. HotTimeAttributes.Stages.Select(stage => stage.BuffId)];
    private static readonly HotTimeRule Default = new(390, false,
        [new(9, 20, 0), new(25, 50, 0), new(65, 75, 0), new(121, 100, 44), new(211, 100, 112)]);

    internal static JsonElement DefaultParameters { get; } = JsonSerializer.SerializeToElement(Default, Json);

    internal static JsonElement Configure(JsonElement? submitted)
    {
        HotTimeRule? rule;
        try { rule = submitted?.Deserialize<HotTimeRule>(Json) ?? (submitted is null ? Default : null); }
        catch (JsonException error) { throw new ArgumentException("热时参数格式无效。", error); }
        if (rule is not { Limit: > 0 and <= ushort.MaxValue } || rule.NativeProgress && rule.Limit == ushort.MaxValue
            || rule.Stages.IsDefaultOrEmpty || rule.Stages.Length != 5
            || rule.Stages.Any(stage => stage.Threshold <= 0 || stage.Threshold > rule.Limit
                || stage.ExperiencePercent is < 0 or > 1000 || stage.Restore < 0 || stage.Restore > stage.Threshold)
            || rule.Stages.Zip(rule.Stages.Skip(1)).Any(pair => pair.First.Threshold >= pair.Second.Threshold))
            throw new ArgumentException("热时需要五个递增的正数阈值，经验百分比应为 0 至 1000，恢复量不得超过该阶段阈值。");
        return JsonSerializer.SerializeToElement(rule, Json);
    }

    internal HotTimeRule Read(EventConfiguration configuration) =>
        (configuration.State ?? configuration.Parameters)?.Deserialize<HotTimeRule>(Json) ?? Default;

    internal bool SupportsNativeProgress(HotTimeRule rule) => rule.NativeProgress
        && nativeContent.Matches(rule.Stages.Select(stage => stage.Threshold).ToArray(),
            rule.Stages.Select(stage => stage.ExperiencePercent).ToArray(), rule.Limit);

    internal static bool AppliesTo(DungeonLayout layout) =>
        layout is { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary };

    internal static IEnumerable<(int Number, HotTimeStage Stage, HotTimeAttributes? Attributes)> DescribeStages(HotTimeRule rule) =>
        rule.Stages.Select((stage, index) =>
        {
            var number = index + 1;
            return (number, stage, rule.AttributeBuffs ? AttributesForStage(number) : null);
        });

    internal HotTimeBuffState AttributeBuffFor(HotTimePlayerState state, bool isPvp, bool returningToTown, DungeonLayout? layout)
    {
        if (!state.HasAttributeProgress || isPvp) return default;
        var active = !returningToTown && layout is not null && AppliesTo(layout)
            ? AttributesForStage(state.AttributeStage)?.BuffId ?? 0
            : 0;
        // Reconcile only the reserved hot-time IDs; the active one is replaced by ID on the client.
        return new(active, active == 0 ? BuffIds : [.. BuffIds.Where(id => id != active)]);
    }

    private static HotTimeAttributes? AttributesForStage(int stage) =>
        stage > 0 && stage <= HotTimeAttributes.Stages.Count ? HotTimeAttributes.Stages[stage - 1] : null;
}

internal sealed record HotTimeRule(int Limit, bool AttributeBuffs, ImmutableArray<HotTimeStage> Stages, bool NativeProgress = false)
{
    internal HotTimePlayerState State(bool active, int consumed, bool hasAttributeProgress)
    {
        var stage = active && consumed <= Limit ? Stages.Length : 0;
        while (stage > 0 && consumed < Stages[stage - 1].Threshold)
            stage--;
        return new(stage, stage == 0 ? 0 : Stages[stage - 1].ExperiencePercent,
            AttributeBuffs ? stage : 0, hasAttributeProgress);
    }

    internal HotTimeAdvance? Advance(int before, int actuallySpent, bool hasAttributeProgress)
    {
        if (before > Limit) return null;
        var after = Math.Min(before + actuallySpent, Limit + 1);
        return new(after, hasAttributeProgress || AttributeBuffs && after >= Stages[0].Threshold,
            Stages.Where(stage => stage.Threshold > before && stage.Threshold <= after).Sum(stage => stage.Restore));
    }
}

internal readonly record struct HotTimeStage(int Threshold, int ExperiencePercent, int Restore);
internal readonly record struct HotTimeAdvance(int Consumed, bool HasAttributeProgress, int Restore);
