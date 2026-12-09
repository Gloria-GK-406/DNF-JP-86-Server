using System.Globalization;
using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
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
    IDungeonDefinitionSource dungeons, ILuckyPickProgressContentSource content, IDailyResetRuleService reset)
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

    internal DateOnly GameDay(DateTimeOffset at) => reset.PeriodDay(at);

    internal (DateOnly Day, DateOnly Week) Calendar(DateTimeOffset at)
    {
        var day = GameDay(at);
        var daysSinceThursday = ((int)day.DayOfWeek - (int)DayOfWeek.Thursday + 7) % 7;
        return (day, day.AddDays(-daysSinceThursday));
    }

    internal bool IsCellOnBoard(ushort key) => key < LuckyPickRules.CellCount;

    internal LuckyPickBoard ProjectBoard(LuckyPickRules rules, DateOnly day, LuckyPickDay? progress,
        IReadOnlyList<LuckyPickDrawRecord> rows)
    {
        var remaining = rules.Remaining(day, progress, rows.Count(row => row.Day == day), rows.Count);
        var clears = progress?.RecommendedClears ?? 0;
        LuckyPickRecommendedProgress? display = rules.EarnedChances && content.HasRecommendedClearMilestones
            ? new(clears, !rules.CanEarnFromClear(day, clears))
            : null;
        return new(remaining, rows.Select(row => row.Cell).ToArray(), display);
    }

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
