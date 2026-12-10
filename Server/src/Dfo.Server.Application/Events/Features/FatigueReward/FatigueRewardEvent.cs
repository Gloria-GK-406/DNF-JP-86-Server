using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardEvent(IItemPlacementRuleService placement)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventParameters, IManagedEventActivationCheck
{
    // A21 maps this EVENT_INFO identity to HUD button 0x42. The managed entry remains separate.
    private const int NativeHudEventId = 156;
    private const string NativeCalendarLink = "fatigue use reward window/0/0";

    public static ManagedEventDefinition Definition { get; } = new(30523, "fatigue-reward",
        new(0, "initial", false, "消耗疲劳累计领奖", "疲劳奖励", "", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(FatigueRewardParameters.Default),
        }, SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var rules = FatigueRewardParameters.Read(configuration.Parameters);
        var play = $"账号每日实际消耗 {rules.RequiredFatigue} 点疲劳后，可在城镇普通聊天输入 !fatigue claim，奖励寄给当前角色。输入 !fatigue 查询进度。";
        if (rules.MatchesNativeContent)
            play = $"在活动日历点击本活动可打开领奖窗口。未达标时也可点击底部疲劳活动图标。{play}";
        var details = string.IsNullOrEmpty(configuration.Description) ? play : $"{play}\n{configuration.Description}";
        var calendar = Definition.DetailedInfo(configuration, rules.MatchesNativeContent ? NativeCalendarLink : "")
            with { Description = details };
        return rules.MatchesNativeContent
            ? [calendar, calendar with { EventId = NativeHudEventId, HasDetail = false, LinkKey = "", StartNotice = "", EndNotice = "" }]
            : [calendar];
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(FatigueRewardParameters.Read(submitted));

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var rules = FatigueRewardParameters.Read(configuration.Parameters);
        var item = await placement.PlacementForAsync(rules.ItemId, ct).ConfigureAwait(false);
        if (item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
            return new("奖励须为可寄送的堆叠物品。");
        return item.StackLimit > 0 && rules.Count > item.StackLimit ? new("奖励数量超过单个附件的堆叠上限。") : new(null);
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
