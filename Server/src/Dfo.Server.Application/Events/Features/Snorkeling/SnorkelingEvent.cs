using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class SnorkelingEvent(SnorkelingRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(SnorkelingContent.EventId, "snorkeling",
        new(0, "initial", false, "夏日海底大冒险", "浮潜", "", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(new { phase = 1 }),
        }, SupportsNewSeason: true)
    {
        Calendar = [new()],
    };

    internal static int Phase(EventConfiguration configuration) =>
        configuration.Parameters?.GetProperty("phase").GetInt32() ?? 1;

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is not { ValueKind: JsonValueKind.Object } value
            || !value.TryGetProperty("phase", out var phase) || phase.ValueKind != JsonValueKind.Number
            || !phase.TryGetInt32(out var number) || number is < 1 or > 3
            || value.EnumerateObject().Count() != 1)
            throw new ArgumentException("浮潜期次必须是 1、2 或 3。");
        return JsonSerializer.SerializeToElement(new { phase = number });
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        JsonSerializer.SerializeToElement(new { phase = Phase(configuration) });

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        [declared[0] with
        {
            ClientSettings = [(uint)SnorkelingContent.Milestone, (uint)Phase(configuration), (uint)SnorkelingContent.MilestoneItem],
        }];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => configuration.Revision == 0 && !prepareState
        ? ValueTask.FromResult(new ManagedEventAvailability(null))
        : rules.CheckContentAsync(Phase(configuration), ct);
}
