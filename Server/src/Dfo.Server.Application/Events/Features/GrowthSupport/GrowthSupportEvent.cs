using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportEvent(IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventParameters,
      IManagedEventActivationCheck, IManagedEventConfigurationConstraint, IManagedEventDynamicSurface
{
    internal static TownNpcPlacement Guide { get; } = new(2, 2, new(780, 210) { NpcId = 20076 }, FacesLeft: true);

    public static ManagedEventDefinition Definition { get; } = new(2531, "growth-support",
        new(0, "initial", false, "全职业成长支援", "成长支援",
            "本期开始后新建的普通角色可参加。奖励绑定账号首个完成达档结算的角色，通过系统邮件送达。",
            "", "", null, null), SupportsNewSeason: true)
    {
        TownNpcs = [new(Guide)],
        Deployment = new("GrowthSupport") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new()],
    };

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        GrowthSupportLevelRewardRuleService.WriteRewards(GrowthSupportLevelRewardRuleService.ReadRewards(submitted));

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        configuration.State ?? configuration.Parameters ?? ConfigureParameters(null);

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared)
    {
        var rewards = GrowthSupportLevelRewardRuleService.ReadRewards(configuration.State ?? configuration.Parameters);
        var levels = string.Join("、", rewards.Select(row => row.Level));
        return [declared[0] with { Description = $"{declared[0].Description} 奖励等级：{levels}。" }];
    }

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        if (!prepareState) return new(null);
        var rewards = GrowthSupportLevelRewardRuleService.ReadRewards(configuration.State ?? configuration.Parameters);
        foreach (var reward in rewards)
        {
            var item = await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false);
            if (item is not { WorldClass: ItemWorldClass.Interchangeable }
                || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot
                || (item.StackLimit > 0 && reward.Count > item.StackLimit))
                return new($"奖励 {reward.ItemId} 无法按配置数量通过邮件发放。");
        }
        return new(null, GrowthSupportLevelRewardRuleService.WriteRewards(rewards));
    }

    public ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if (current.State is not null)
            throw new ArgumentException("活动首次启用后已固定规则，请创建新期次。");
        return ValueTask.CompletedTask;
    }
}
