using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed record RecommendedClearTier(int Clears, int ItemId, int Count);

internal sealed record RecommendedClearRules(int MinimumLevel, int[] ExcludedDungeonIds, RecommendedClearTier[] Tiers);

internal sealed class RecommendedClearRuleService(RecommendedClearRules defaults,
    IDungeonDefinitionSource dungeons, IItemPlacementRuleService items)
{
    internal RecommendedClearRules Read(EventConfiguration configuration) =>
        configuration.State is { } state ? state.Deserialize<RecommendedClearRules>()
            ?? throw new InvalidDataException("适正通关活动规则无效。")
            : defaults;

    internal async ValueTask<ManagedEventAvailability> VerifyAsync(EventConfiguration configuration, bool freeze, CancellationToken ct)
    {
        try
        {
            var rules = Read(configuration);
            if (rules.MinimumLevel is < 1 or > byte.MaxValue || rules.ExcludedDungeonIds is null
                || rules.ExcludedDungeonIds.Any(id => id <= 0)
                || rules.Tiers is not { Length: > 0 and <= 6 })
                return new("适正通关门槛、排除图或档位数量无效。");

            var previous = 0;
            foreach (var tier in rules.Tiers)
            {
                if (tier is null || tier.Clears <= previous || tier.Clears > 100
                    || tier.ItemId <= 0 || tier.Count is <= 0 or > 1000)
                    return new("适正通关档位须严格递增，奖品及数量须有效。");
                previous = tier.Clears;

                if (freeze)
                {
                    var placement = await items.PlacementForAsync(tier.ItemId, ct).ConfigureAwait(false);
                    if (placement is not { WorldClass: ItemWorldClass.Interchangeable }
                        || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                        return new($"奖品 {tier.ItemId} 须为可邮寄的堆叠物品。");
                }
            }
            return new(null, freeze ? JsonSerializer.SerializeToElement(rules) : null);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or IOException)
        {
            return new(error.Message);
        }
    }

    internal async ValueTask<bool> IsEligibleAsync(RecommendedClearRules rules, int dungeonId, int level, CancellationToken ct) =>
        level >= rules.MinimumLevel && !rules.ExcludedDungeonIds.Contains(dungeonId)
        && await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } definition
        && DungeonRecommendation.IsRecommended(definition, level);
}
