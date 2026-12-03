using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

// Identity 7 is the drop ratio slot of the 70 server (CItemDropRatioEvent); A21 is only known to list it.
internal sealed class DropRateEvent : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventParameters
{
    internal const int ActivityId = 7;
    public static ManagedEventDefinition Definition { get; } = new(ActivityId, "drop-rate",
        new(0, "initial", false, "爆率提升", "爆率提升", "活动期间地面掉落的抽取次数增加。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var info = Definition.DetailedInfo(configuration, "");
        if (Rate(DropDrawMultiplierParameters.Read(configuration.Parameters)) is not { } rate) return [info];
        return [info with { Title = $"{rate}爆率活动", ShortName = $"{rate}爆率", Description = $"爆率{rate}。{info.Description}" }];
    }

    /// <summary>How the multipliers read to players; null when nothing is raised.</summary>
    private static string? Rate(DropDrawMultipliers configured)
    {
        var values = DropDrawEntries.All.Select(configured.For).ToArray();
        var highest = values.Max();
        if (highest == DropDrawMultipliers.Minimum) return null;
        return values.All(value => value == highest) ? $"{highest}倍" : $"最高{highest}倍";
    }

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is not { } parameters) throw new ArgumentException("请配置掉落倍率。");
        Dictionary<DropDrawEntry, int> values;
        try
        {
            values = DropDrawMultiplierParameters.Parse(parameters) ?? throw new ArgumentException("请配置掉落倍率。");
        }
        catch (JsonException error)
        {
            throw new ArgumentException("掉落倍率必须为键到整数的对象。", error);
        }
        catch (InvalidDropDrawMultiplierException error)
        {
            throw new ArgumentException($"掉落倍率无效：{error.Key}={error.Multiplier}。", error);
        }
        return JsonSerializer.SerializeToElement(values.ToDictionary(pair => DropDrawEntries.KeyOf(pair.Key), pair => pair.Value));
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;
}
