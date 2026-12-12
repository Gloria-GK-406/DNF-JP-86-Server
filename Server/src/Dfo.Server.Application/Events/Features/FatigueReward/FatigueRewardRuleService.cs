using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardRuleService(IItemPlacementRuleService placement)
{
    // The A21 window loads its threshold and reward from the PVF, so the server keeps the same values.
    internal FatigueRewardRule Rule { get; } = new(80, 10089840, 1);

    internal async ValueTask<(FatigueRewardRule Rule, string? UnavailableReason)> ReadAvailableAsync(CancellationToken ct)
    {
        var item = await placement.PlacementForAsync(Rule.ItemId, ct).ConfigureAwait(false);
        return item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot
            ? (Rule, "PVF 缺少可寄送的疲劳奖励物品。")
            : (Rule, null);
    }
}

internal sealed record FatigueRewardRule(int RequiredFatigue, int ItemId, int Count);
