using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Inventory;
using static Dfo.Server.Application.Events.PhoenixWeaponEvent;

namespace Dfo.Server.Application.Events;

public sealed class PhoenixWeaponRuleService(IPhoenixWeaponDefinitionSource definitions, IItemPlacementRuleService items,
    IPackageOpeningDefinitionSource packages, IDungeonDefinitionSource dungeons)
{
    internal async ValueTask<PhoenixLevelReward?> FindLevelRewardAsync(int tier, byte level, CancellationToken ct)
    {
        var rewards = definitions.ReadLevels();
        if (tier < 0 || tier >= rewards.Count || level < rewards[tier].RequiredLevel) return null;
        var reward = rewards[tier];
        return await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null ? reward : null;
    }

    internal PhoenixLevelReward? UpgradeReward() => definitions.ReadUpgradeReward();
    internal int? PermanentVoucher() => definitions.ReadPermanentVoucher();

    internal async ValueTask<PhoenixClearReward?> FindClearRewardAsync(int tier, int clears, CancellationToken ct)
    {
        var rewards = definitions.ReadClearRewards();
        if (tier < 0 || tier >= rewards.Count || clears < rewards[tier].RequiredClears) return null;
        var reward = rewards[tier];
        return await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null ? reward : null;
    }

    internal async ValueTask<PhoenixLevelReward?> FindDeliverableUpgradeRewardAsync(CancellationToken ct) =>
        UpgradeReward() is { } reward && await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null
            ? reward : null;

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal async ValueTask<bool> CanBindStarterWeaponAsync(int template, CancellationToken ct) =>
        definitions.HasWeaponPair(template)
        && await items.PlacementForAsync(template + 1, ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false };

    internal async ValueTask<ManagedEventAvailability> CheckWeaponContentAsync(CancellationToken ct)
    {
        try
        {
            if (await items.PlacementForAsync(PhoenixStarterOpening.BoxItemId, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Interchangeable }
                || await packages.GetAsync(PhoenixStarterOpening.BoxItemId, ct).ConfigureAwait(false) is not
                    { Kind: OpeningPackageKind.Selection, SelectionCount: 1, Diagnostics.IsEmpty: true })
                return new("当前内容缺少可开启的凤凰武器自选礼盒。");
            foreach (var template in new[] { ShortSword, ShortSword + 1, Katana, Katana + 1 })
            {
                if (await items.PlacementForAsync(template, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false }
                    || await items.WornSlotForAsync(template, ct).ConfigureAwait(false) != EquipmentGrowthDomainService.WeaponSlot)
                    return new("当前内容缺少可用的凤凰武器模板。");
            }
            return await items.PlacementForAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { WorldClass: ItemWorldClass.Interchangeable, Lifetime.IsLimited: false }
                && await packages.GetAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { Kind: OpeningPackageKind.Selection, SelectionCount: 1, Diagnostics.IsEmpty: true } box
                && box.Categories.Any(category => category.Rewards.Any(reward => reward.Upgrade == 12))
                ? new(null) : new("当前内容缺少可开启的 +12 镇魂武器礼盒。");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取凤凰武器活动内容。{error.Message}");
        }
    }
}
