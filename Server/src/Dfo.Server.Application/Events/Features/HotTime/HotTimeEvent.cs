using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events.Features.HotTime;

public sealed class HotTimeEvent : IManagedEventDeclaration, IManagedEventInfoContribution,
    IManagedEventParameters, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HotTimeSettings Default = new(390, false,
        [new(9, 20, 0), new(25, 50, 0), new(65, 75, 0), new(121, 100, 44), new(211, 100, 112)]);

    public static ManagedEventDefinition Definition { get; } = new(509, "hot-time",
        new(0, "initial", false, "疲劳燃烧", "热时", "活动期间，在普通地下城消耗疲劳可提升燃烧阶段。",
            "", "", null, null) { Parameters = JsonSerializer.SerializeToElement(Default, Json) },
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public static bool AppliesTo(DungeonLayout layout) =>
        layout is { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary };

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        HotTimeSettings? settings;
        try { settings = submitted?.Deserialize<HotTimeSettings>(Json) ?? (submitted is null ? Default : null); }
        catch (JsonException error) { throw new ArgumentException("热时参数格式无效。", error); }
        if (settings is not { Limit: > 0 and <= ushort.MaxValue, Stages.Length: 5 }
            || settings.Stages.Any(stage => stage.Threshold <= 0 || stage.Threshold > settings.Limit
                || stage.ExperiencePercent is < 0 or > 1000 || stage.Restore < 0 || stage.Restore > stage.Threshold)
            || settings.Stages.Zip(settings.Stages.Skip(1)).Any(pair => pair.First.Threshold >= pair.Second.Threshold))
            throw new ArgumentException("热时需要五个递增的正数阈值，经验百分比应为 0 至 1000，恢复量不得超过该阶段阈值。");
        return JsonSerializer.SerializeToElement(settings, Json);
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(null, prepareState ? configuration.Parameters : null));

    public ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct) => current.State.HasValue
        ? ValueTask.FromException(new ArgumentException("已启用过的热时期次保留原规则，需通过新建期次调整。"))
        : ValueTask.CompletedTask;

    internal static HotTimeSettings Settings(EventConfiguration configuration) =>
        (configuration.State ?? configuration.Parameters)?.Deserialize<HotTimeSettings>(Json) ?? Default;
}

internal sealed record HotTimeSettings(int Limit, bool AttributeBuffs, HotTimeStage[] Stages);
internal readonly record struct HotTimeStage(int Threshold, int ExperiencePercent, int Restore);
