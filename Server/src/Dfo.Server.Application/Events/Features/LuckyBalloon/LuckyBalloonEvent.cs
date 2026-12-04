using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

public sealed class LuckyBalloonEvent(IItemPlacementRuleService items) :
    IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventParameters, IManagedEventActivationCheck
{
    internal const int WeeklyResetLimit = 3;
    public static ManagedEventDefinition Definition { get; } = new(2356, "lucky-balloon",
        new(0, "initial", false, "幸运气球", "幸运气球", "通关推荐地下城获得彩镖。在城镇输入 !balloon 可查看盘面和玩法。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        return [Definition.DetailedInfo(configuration, "lucky balloon/0/0") with
        {
            ClientSettings = [490002058, 490002059, 490002060, 490002061, WeeklyResetLimit, (uint)parameters.ClearsPerReset, 1],
        }];
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(LuckyBalloonParameters.Parse(submitted), LuckyBalloonParameters.Json);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => ConfigureParameters(configuration.Parameters);

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        var reward = LuckyBalloonParameters.Parse(configuration.Parameters);
        return new(await reward.RewardAvailableAsync(items, ct).ConfigureAwait(false)
            ? null : "幸运气球奖品须为可邮寄的堆叠物品。");
    }
}

internal sealed record LuckyBalloonParameters
{
    internal static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public int DartsPerColorPerClear { get; init; } = 2;
    public int DailyDartClears { get; init; } = 8;
    public int ClearsPerReset { get; init; } = 30;
    public int RewardItemId { get; init; } = 3037;
    public int RewardCountPerColor { get; init; } = 10;

    internal async ValueTask<bool> RewardAvailableAsync(IItemPlacementRuleService items, CancellationToken ct) =>
        (await items.PlacementForAsync(RewardItemId, ct).ConfigureAwait(false))?.WorldClass == ItemWorldClass.Interchangeable;

    internal static LuckyBalloonParameters Parse(JsonElement? input)
    {
        LuckyBalloonParameters parameters;
        try
        {
            parameters = input is { } json
                ? json.Deserialize<LuckyBalloonParameters>(Json) ?? throw new JsonException()
                : new();
        }
        catch (JsonException error)
        {
            throw new ArgumentException("幸运气球参数须为有效 JSON 对象。", error);
        }
        if (parameters.DartsPerColorPerClear is < 1 or > 16 || parameters.DailyDartClears is < 1 or > 30
            || parameters.ClearsPerReset is < 1 or > 100 || parameters.RewardItemId <= 0
            || parameters.RewardCountPerColor is < 1 or > 100)
            throw new ArgumentException("幸运气球次数或奖励参数超出范围。");
        return parameters;
    }
}

internal static class LuckyBalloonRegistration
{
    internal static IServiceCollection AddLuckyBalloon(this IServiceCollection services)
    {
        services.AddManagedEvent<LuckyBalloonEvent>();
        services.AddSingleton<LuckyBalloonRuleService>();
        services.AddSingleton<ILuckyBalloonDomainService, LuckyBalloonDomainService>();
        return services;
    }
}
