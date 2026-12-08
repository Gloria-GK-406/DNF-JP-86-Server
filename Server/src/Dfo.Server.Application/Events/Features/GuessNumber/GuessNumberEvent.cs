using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

public sealed class GuessNumberEvent(IItemPlacementRuleService placement, IStackableActionDefinitionSource actions)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public const int DigitalBox = 490001893;
    internal const int MinimumLevel = 17;
    internal const int GuideNpcId = 20157;
    internal static TownNpcPlacement Guide { get; } = new(2, 2, new(650, 208) { NpcId = GuideNpcId }, FacesLeft: true);
    internal const int FirstDigit = 490001902;
    internal const int Win = 490001891;
    internal const int Miss = 490001874;
    internal const int Medal = 490001872;
    internal const int Daily = 490001892;
    internal const int Attempts = 490001876;
    internal const int Wins15 = 490001877;
    internal const int Wins25 = 490001878;

    public static ManagedEventDefinition Definition { get; } = new(2359, "guess-number",
        new(0, "initial", false, "决战人工智能", "猜数", "从城镇底部活动入口打开猜数窗口。",
            "", "", null, null) { Parameters = JsonSerializer.SerializeToElement(new GuessNumberSettings()) }, SupportsNewSeason: true);

    internal static int DigitItem(int digit) => digit == -1 ? DigitalBox : FirstDigit + digit;

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is null) return Definition.InitialConfiguration.Parameters!.Value;
        if (submitted.Value.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("猜数参数须为 JSON 对象。");
        var settings = new GuessNumberSettings();
        foreach (var entry in submitted.Value.EnumerateObject())
        {
            settings = entry.Name switch
            {
                "dailyRounds" when entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetInt32(out var n)
                    && n is >= 1 and <= 3 => settings with { DailyRounds = n },
                "boxDropPercent" when entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetInt32(out var n)
                    && n is >= 0 and <= 100 => settings with { BoxDropPercent = n },
                "rewardsEnabled" when entry.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    => settings with { RewardsEnabled = entry.Value.GetBoolean() },
                _ => throw new ArgumentException($"无效的猜数参数 {entry.Name}。"),
            };
        }
        return JsonSerializer.SerializeToElement(settings);
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        JsonSerializer.SerializeToElement(GuessNumberSettings.Read(configuration));

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            for (var digit = -1; digit <= 9; digit++)
            {
                var itemId = DigitItem(digit);
                if (await actions.GetAsync(itemId, ct) is not { IsReadable: true, GuessNumberDigit: int operand } || operand != digit
                    || await placement.PlacementForAsync(itemId, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                    return new($"猜数道具 {itemId} 缺少可用的数字动作或物品定义。");
            }
            if (!GuessNumberSettings.Read(configuration).RewardsEnabled) return new(null);
            foreach (var item in new[] { Win, Miss, Medal, Daily, Attempts, Wins15, Wins25 })
                if (await placement.PlacementForAsync(item, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                    return new($"猜数道具 {item} 缺少堆叠物品定义。");
            return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"读取猜数内容失败。{error.Message}");
        }
    }
}

internal sealed record GuessNumberSettings(
    [property: System.Text.Json.Serialization.JsonPropertyName("dailyRounds")] int DailyRounds = 3,
    [property: System.Text.Json.Serialization.JsonPropertyName("boxDropPercent")] int BoxDropPercent = 5,
    [property: System.Text.Json.Serialization.JsonPropertyName("rewardsEnabled")] bool RewardsEnabled = true)
{
    internal static GuessNumberSettings Read(EventConfiguration configuration) =>
        configuration.Parameters?.Deserialize<GuessNumberSettings>() ?? new();
}

internal static class GuessNumberRegistration
{
    internal static void AddGuessNumber(this IServiceCollection services)
    {
        services.AddManagedEvent<GuessNumberEvent>();
        services.AddSingleton<IGuessNumberDomainService, GuessNumberDomainService>();
        services.AddSingleton<IWorldDropContribution, GuessNumberWorldDrop>();
    }
}
