using System.Globalization;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class SlotMachineRuleService(IConfigurationSection configuration, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons)
{
    private readonly SlotMachineRules defaults = ReadDefaults(configuration);

    internal SlotMachineRules? ReadSeason(EventConfiguration configuration) =>
        ReadFrozen(configuration) is { IsValid: true } rules ? rules : null;

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var rules = ReadFrozen(configuration) ?? defaults;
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

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    private static SlotMachineRules? ReadFrozen(EventConfiguration configuration) =>
        configuration.State?.Deserialize<SlotMachineRules>();

    private static SlotMachineRules ReadDefaults(IConfigurationSection section)
    {
        var defaults = SlotMachineRules.Defaults();
        var symbols = section.GetSection("Symbols").GetChildren().ToArray();
        return new(
            Read(section["WeekdayRounds"], defaults.WeekdayRounds),
            Read(section["WeekendRounds"], defaults.WeekendRounds),
            Read(section["FallbackItemId"], defaults.FallbackItemId),
            Read(section["FallbackCount"], defaults.FallbackCount),
            symbols.Length == 0 ? defaults.Reels
                : symbols.Select(row => new SlotMachineSymbol(Read(row["ItemId"], 0), Read(row["Count"], 0), Read(row["Weight"], 0))).ToArray(),
            Read(section["DailyCap"], defaults.DailyCap), Read(section["MissWeight"], defaults.MissWeight));
    }

    private static int Read(string? value, int fallback) => value is null
        ? fallback : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
}
