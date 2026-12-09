using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class BingoEvent : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(9696, "bingo",
        new(0, "initial", false, "宾果", "宾果", "在普通聊天输入 !bingo 查看棋盘。", "", "", null, null)
        { Parameters = BingoRules.ToParameters(BingoRules.Default) }, SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public JsonElement ConfigureParameters(JsonElement? submitted) => BingoRules.ToParameters(BingoRules.Read(submitted));

    public JsonElement? DescribeParameters(EventConfiguration configuration) => BingoRules.ToParameters(BingoRules.Read(configuration.Parameters));
}

internal sealed record BingoRules(int DailyCubes, int GoldPerLine)
{
    public static BingoRules Default { get; } = new(3, 1_000);

    public static JsonElement ToParameters(BingoRules rules) =>
        JsonSerializer.SerializeToElement(new { dailyCubes = rules.DailyCubes, goldPerLine = rules.GoldPerLine });

    public static BingoRules Read(JsonElement? submitted)
    {
        if (submitted is not { } value) return Default;
        if (value.ValueKind != JsonValueKind.Object
            || value.EnumerateObject().Count() != 2
            || !value.TryGetProperty("dailyCubes", out var daily) || daily.ValueKind != JsonValueKind.Number
            || !daily.TryGetInt32(out var limit) || limit is < 1 or > 30
            || !value.TryGetProperty("goldPerLine", out var gold) || gold.ValueKind != JsonValueKind.Number
            || !gold.TryGetInt32(out var amount) || amount is < 1 or > 100_000)
            throw new ArgumentException("宾果每日箱数需为 1–30，单档金币需为 1–100000。");
        return new(limit, amount);
    }
}

internal static class BingoRegistration
{
    internal static IServiceCollection AddBingo(this IServiceCollection services)
    {
        services.AddManagedEvent<BingoEvent>();
        services.AddSingleton<BingoDungeonRuleService>();
        services.AddSingleton<BingoTownNpcRuleService>();
        services.AddSingleton<IBingoDomainService, BingoDomainService>();
        return services;
    }
}
