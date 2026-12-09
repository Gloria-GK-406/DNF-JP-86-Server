using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class SlotMachineEvent(SlotMachineRules defaults, IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(SlotMachineActivity.EventId, "slot-machine",
        new(0, "initial", false, "疯狂拼图玩转袖珍罐", "好运袖珍罐", "开始拼图后点击组合图案，奖励通过邮箱领取。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { HasDetail = false }];

    internal static SlotMachineRules? FrozenRules(EventConfiguration configuration) =>
        configuration.State?.Deserialize<SlotMachineRules>();

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        var rules = FrozenRules(configuration) ?? defaults;
        if (!rules.IsValid) return new("袖珍罐拼图次数、图案或奖励配置无效。");
        foreach (var item in rules.Reels.Select(row => row.ItemId).Append(rules.FallbackItemId).Where(id => id > 0).Distinct())
        {
            var placement = await items.PlacementForAsync(item, ct).ConfigureAwait(false);
            if (placement is not { WorldClass: ItemWorldClass.Interchangeable }
                || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                return new($"袖珍罐拼图奖励 {item} 不是可邮寄的堆叠物品。");
        }
        return new(null, prepareState ? JsonSerializer.SerializeToElement(rules) : null);
    }
}
