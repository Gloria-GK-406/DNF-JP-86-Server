using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardRuleService(IItemPlacementRuleService placement)
{
    internal FatigueRewardParameters Read(EventConfiguration configuration) =>
        FatigueRewardParameters.Read(configuration.Parameters);

    internal JsonElement Configure(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(FatigueRewardParameters.Read(submitted));

    internal async ValueTask<(FatigueRewardParameters Rule, string? UnavailableReason)> ReadAvailableAsync(
        EventConfiguration configuration, CancellationToken ct)
    {
        var rule = Read(configuration);
        var item = await placement.PlacementForAsync(rule.ItemId, ct).ConfigureAwait(false);
        if (item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
            return (rule, "奖励须为可寄送的堆叠物品。");
        return item.StackLimit > 0 && rule.Count > item.StackLimit ? (rule, "奖励数量超过单个附件的堆叠上限。") : (rule, null);
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record FatigueRewardParameters(
    [property: JsonPropertyName("requiredFatigue"), JsonRequired] int RequiredFatigue,
    [property: JsonPropertyName("itemId"), JsonRequired] int ItemId,
    [property: JsonPropertyName("count"), JsonRequired] int Count)
{
    public static FatigueRewardParameters Default { get; } = new(80, 10089840, 1);

    [JsonIgnore]
    public bool MatchesNativeContent => this == Default;

    public static FatigueRewardParameters Read(JsonElement? value)
    {
        try
        {
            if (value?.Deserialize<FatigueRewardParameters>() is { RequiredFatigue: >= 1 and <= 10000,
                ItemId: > 0, Count: >= 1 and <= 1000 } rules)
                return rules;
        }
        catch (JsonException error)
        {
            throw new ArgumentException("疲劳奖励参数须包含整数门槛、物品编号及数量。", error);
        }
        throw new ArgumentException("疲劳门槛须在 1–10000，物品编号须为正整数，数量须在 1–1000。");
    }
}
