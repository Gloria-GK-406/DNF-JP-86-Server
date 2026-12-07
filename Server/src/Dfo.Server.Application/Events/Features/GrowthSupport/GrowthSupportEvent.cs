using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportEvent(IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventParameters,
      IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    internal static TownNpcPlacement Guide { get; } = new(2, 2, new(780, 210) { NpcId = 20076 }, FacesLeft: true);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly GrowthSupportReward[] Defaults =
    [
        new(10, 10005922, 1), new(20, 10005923, 1), new(30, 10005924, 1), new(40, 10005925, 1),
        new(50, 10005926, 1), new(60, 10005927, 1), new(70, 10005928, 1), new(80, 10005929, 1),
    ];

    public static ManagedEventDefinition Definition { get; } = new(2531, "growth-support",
        new(0, "initial", false, "全职业成长支援", "成长支援",
            "本期开始后新建的普通角色可参加。奖励绑定账号首个完成达档结算的角色，通过系统邮件送达。",
            "", "", null, null), SupportsNewSeason: true);

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(ReadRewards(submitted), Json);

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        configuration.State ?? configuration.Parameters ?? ConfigureParameters(null);

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var info = Definition.DetailedInfo(configuration, "");
        var levels = string.Join("、", ReadRewards(configuration.State ?? configuration.Parameters).Select(row => row.Level));
        return [info with { Description = $"{info.Description} 奖励等级：{levels}。" }];
    }

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        if (!prepareState) return new(null);
        var rewards = ReadRewards(configuration.State ?? configuration.Parameters);
        foreach (var reward in rewards)
        {
            var item = await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false);
            if (item is not { WorldClass: ItemWorldClass.Interchangeable }
                || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot
                || (item.StackLimit > 0 && reward.Count > item.StackLimit))
                return new($"奖励 {reward.ItemId} 无法按配置数量通过邮件发放。");
        }
        return new(null, JsonSerializer.SerializeToElement(rewards, Json));
    }

    public ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if (current.State is not null)
            throw new ArgumentException("活动首次启用后已固定规则，请创建新期次。");
        return ValueTask.CompletedTask;
    }

    internal static GrowthSupportReward[] ReadRewards(JsonElement? value)
    {
        if (value is null) return Defaults;

        GrowthSupportReward[]? rows;
        try { rows = value.Value.Deserialize<GrowthSupportReward[]>(Json); }
        catch (JsonException error) { throw new ArgumentException("成长奖励必须为等级、物品和数量数组。", error); }
        if (rows is not { Length: >= 1 and <= 20 }
            || rows.Any(row => row is null || row.Level is < 2 or > 86 || row.ItemId <= 0 || row.Count is < 1 or > 100)
            || rows.Select(row => row.Level).Distinct().Count() != rows.Length)
            throw new ArgumentException("设置 1 至 20 个不同的 Lv2–86 档位，每档填写正物品编号与 1 至 100 件。");
        return rows.OrderBy(row => row.Level).ToArray();
    }

    internal sealed record GrowthSupportReward(int Level, int ItemId, int Count);
}
