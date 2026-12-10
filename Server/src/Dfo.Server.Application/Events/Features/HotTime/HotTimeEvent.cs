using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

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
        var calendar = Definition.DetailedInfo(configuration, "");
        return rules.SupportsNativeProgress(rules.Read(configuration))
            ? [calendar, calendar with { EventId = NativeBurningEventId, HasDetail = false, StartNotice = "", EndNotice = "" }]
            : [calendar];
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
