using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardRuleService(IItemPlacementRuleService placement)
{
    // The A21 window loads its threshold and reward from the PVF, so the server keeps the same values.
    internal const int RequiredFatigue = 80;
    internal const int ItemId = 10089840;
    internal const int Count = 1;

    internal async ValueTask<string?> CheckAvailabilityAsync(CancellationToken ct)
    {
        var item = await placement.PlacementForAsync(ItemId, ct).ConfigureAwait(false);
        return item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot
            ? "PVF 缺少可寄送的疲劳奖励物品。"
            : null;
    }
}
