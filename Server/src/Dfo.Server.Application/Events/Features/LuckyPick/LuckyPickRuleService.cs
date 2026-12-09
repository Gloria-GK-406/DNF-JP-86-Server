using System.Globalization;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickRuleService(LuckyPickRules configured, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons, ILuckyPickProgressContentSource content)
{
    internal LuckyPickRules? ReadSeason(EventConfiguration configuration) =>
        ReadFrozen(configuration) is { IsValid: true } rules ? rules : null;

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var rules = ReadFrozen(configuration) ?? configured;
        if (!rules.IsValid) return new("抽签次数、保底或奖池配置无效。");
        foreach (var prize in rules.Prizes)
        {
            var placement = await items.PlacementForAsync(prize.ItemId, ct).ConfigureAwait(false);
            if (placement is not { WorldClass: ItemWorldClass.Interchangeable }
                || placement.Destination.Space is BusinessInventorySpace.VirtualResource or BusinessInventorySpace.TowerQuickSlot)
                return new($"抽签奖励 {prize.ItemId} 不是可邮寄的堆叠物品。");
        }
        return new(null, prepareState ? JsonSerializer.SerializeToElement(rules) : null);
    }

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal LuckyPickRecommendedProgress? ProjectProgress(LuckyPickRules rules, DateOnly day, int clears) =>
        rules.EarnedChances && content.HasRecommendedClearMilestones
            ? new(clears, clears >= rules.ClearLimit(day))
            : null;

    internal static LuckyPickRules ReadDefaults(IConfigurationSection section)
    {
        var defaults = LuckyPickRules.Defaults();
        var prizes = section.GetSection("Prizes").GetChildren().ToArray();
        return new LuckyPickRules(Read(section["DailyDraws"], defaults.DailyDraws),
            Read(section["GuaranteedDraw"], defaults.GuaranteedDraw),
            prizes.Length == 0 ? defaults.Prizes
                : prizes.Select(p => new LuckyPickPrize(Read(p["ItemId"], 0), Read(p["Count"], 0), Read(p["Weight"], 0))).ToArray())
        {
            EarnedChances = section.GetValue("EarnedChances", defaults.EarnedChances),
        };
    }

    private static LuckyPickRules? ReadFrozen(EventConfiguration configuration) =>
        configuration.State?.Deserialize<LuckyPickRules>();

    private static int Read(string? value, int fallback) => value is null
        ? fallback : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
}
