using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class MahjongEvent(MahjongRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    internal const int WindowEventId = 458;

    private static readonly JsonSerializerOptions ParametersOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static ManagedEventDefinition Definition { get; } = new(MahjongDefinition.EventId, "mahjong",
        new EventConfiguration(0, "initial", false, "麻将挑战", "麻将", "在城镇参加活动，摸牌和弃牌以完成牌组。", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(new MahjongSettings(), ParametersOptions),
        }, SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
    [
        Definition.DetailedInfo(configuration, "") with { HasDetail = false },
        Definition.DetailedInfo(configuration, "chn mahjong event window/0/0") with { EventId = WindowEventId },
    ];

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        try
        {
            return JsonSerializer.SerializeToElement(ReadSettings(submitted), ParametersOptions);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("麻将参数仅接受布尔字段 promptWindow 和 awardTickets。", ex);
        }
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        JsonSerializer.SerializeToElement(ReadSettings(configuration.Parameters), ParametersOptions);

    internal static MahjongSettings ReadSettings(JsonElement? parameters) =>
        parameters is { } value ? value.Deserialize<MahjongSettings>(ParametersOptions)
            ?? throw new JsonException("Missing Mahjong settings.") : new();

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            var definition = await rules.LoadAsync(configuration, ct).ConfigureAwait(false);
            return new(null, prepareState ? JsonSerializer.SerializeToElement(definition) : null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or KeyNotFoundException)
        {
            return new(ex.Message);
        }
    }
}
