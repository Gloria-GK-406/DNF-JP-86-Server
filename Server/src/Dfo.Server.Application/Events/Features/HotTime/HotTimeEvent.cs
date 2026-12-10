using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Events.Features.HotTime;

namespace Dfo.Server.Application.Events.Features.HotTime;

public sealed class HotTimeEvent(HotTimeRuleService rules) : IManagedEventDeclaration, IManagedEventInfoContribution,
    IManagedEventParameters, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    public static ManagedEventDefinition Definition { get; } = new(509, "hot-time",
        new(0, "initial", false, "疲劳燃烧", "热时", "活动期间，在普通地下城消耗疲劳可提升燃烧阶段。",
            "", "", null, null) { Parameters = HotTimeRuleService.DefaultParameters },
        SupportsNewSeason: true);

    public const int NativeBurningEventId = 15;

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var rule = rules.Read(configuration);
        var nativeProgress = rules.SupportsNativeProgress(rule);
        var calendar = Definition.DetailedInfo(configuration, "") with
        {
            Description = Describe(rule, nativeProgress, configuration.Description),
        };
        return nativeProgress
            ? [calendar, calendar with { EventId = NativeBurningEventId, HasDetail = false, StartNotice = "", EndNotice = "" }]
            : [calendar];
    }

    private static string Describe(HotTimeRule rule, bool nativeProgress, string description)
    {
        var lines = new List<string>
        {
            "活动期间，普通地下城实际扣除的疲劳按角色累计。同一趟地下城重走已到过的房间，以及练习模式，都不会增加进度。",
            "回城、换线和重登后可继续累计。恢复疲劳会增加可用余额，累计仍保留。",
            $"单日累计超过 {rule.Limit} 点后热时结束，北京时间每日 06:00 重置。",
        };
        if (nativeProgress)
            lines.Add("在屏幕底部疲劳条附近查看当前阶段。X/Y 表示本段离下一阶段还差 X 点，本段共需消耗 Y 点。");
        for (var index = 0; index < rule.Stages.Length; index++)
        {
            var stage = rule.Stages[index];
            var line = $"第 {index + 1} 段（累计 {stage.Threshold} 点） 通关经验 +{stage.ExperiencePercent}%";
            if (rule.AttributeBuffs)
            {
                var attributes = HotTimeAttributes.Stages[index];
                line += $"，四维 +{attributes.AllStats}";
                if (attributes.SkillLevels > 0) line += $"，技能等级 +{attributes.SkillLevels}";
                if (attributes.CooldownReduction > 0) line += $"，技能冷却 −{attributes.CooldownReduction}%";
            }
            if (stage.Restore > 0) line += $"，达到时恢复 {stage.Restore} 点疲劳";
            lines.Add(line);
        }
        if (!string.IsNullOrWhiteSpace(description) && description != Definition.InitialConfiguration.Description)
            lines.Add(description);
        return string.Join('\n', lines);
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) => HotTimeRuleService.Configure(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(
            rules.Read(configuration) is { NativeProgress: true } rule && !rules.SupportsNativeProgress(rule)
                ? "原生热时阶段表与本期配置不一致，请使用同一份热时 PVF。" : null,
            prepareState ? configuration.Parameters : null));

    public ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct) => current.State.HasValue
        ? ValueTask.FromException(new ArgumentException("已启用过的热时期次保留原规则，需通过新建期次调整。"))
        : ValueTask.CompletedTask;
}
