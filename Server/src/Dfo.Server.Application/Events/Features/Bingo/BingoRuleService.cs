using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed record BingoParameters(int DailyCubes, int GoldPerLine, int BoxDropPercent);

internal sealed class BingoRuleService(IDungeonDefinitionSource dungeons)
{
    private static BingoParameters Default { get; } = new(3, 1_000, 5);
    internal static JsonElement DefaultParameters => Serialize(Default);

    internal JsonElement Configure(JsonElement? submitted) => Serialize(ReadParameters(submitted));
    internal BingoParameters Read(EventConfiguration configuration) => ReadParameters(configuration.Parameters);
    internal JsonElement Describe(EventConfiguration configuration) => Serialize(Read(configuration));

    public async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct) is { } dungeon && DungeonRecommendation.IsRecommended(dungeon, level);

    internal bool CanDrawBox(MonsterDropContext context) =>
        context.RandomDropCount != 0 && context.MonsterRank is >= 0 and <= 3;

    internal async ValueTask<IReadOnlyList<RolledDrop>> RollBoxesAsync(MonsterDropContext context,
        EventConfiguration configuration, int level, CancellationToken ct)
    {
        var chance = Read(configuration).BoxDropPercent;
        if (chance == 0 || !await IsRecommendedAsync(context.DungeonId, level, ct).ConfigureAwait(false))
            return [];

        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ 0x4249_4E47_4F42_4F58UL;
        var result = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (!random.Hits(chance, 100)) continue;
            var item = BingoNativeContent.FirstBoxItemId + random.Next(BingoNativeContent.BoxBands) - 1;
            result.Add(new(item, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return result;
    }

    private static JsonElement Serialize(BingoParameters rules) =>
        JsonSerializer.SerializeToElement(new { dailyCubes = rules.DailyCubes, goldPerLine = rules.GoldPerLine, boxDropPercent = rules.BoxDropPercent });

    private static BingoParameters ReadParameters(JsonElement? submitted)
    {
        if (submitted is not { } value) return Default;
        if (value.ValueKind != JsonValueKind.Object
            || value.EnumerateObject().Any(property => property.Name is not ("dailyCubes" or "goldPerLine" or "boxDropPercent"))
            || value.EnumerateObject().Select(property => property.Name).Distinct().Count() != value.EnumerateObject().Count()
            || !value.TryGetProperty("dailyCubes", out var daily) || daily.ValueKind != JsonValueKind.Number
            || !daily.TryGetInt32(out var limit) || limit is < 1 or > 30
            || !value.TryGetProperty("goldPerLine", out var gold) || gold.ValueKind != JsonValueKind.Number
            || !gold.TryGetInt32(out var amount) || amount is < 1 or > 100_000)
            throw new ArgumentException("宾果每日箱数需为 1–30，单档金币需为 1–100000。");
        var chance = Default.BoxDropPercent;
        if (value.TryGetProperty("boxDropPercent", out var box)
            && (box.ValueKind != JsonValueKind.Number || !box.TryGetInt32(out chance) || chance is < 0 or > 100))
            throw new ArgumentException("数字揭秘赢好礼的箱子掉率须为 0–100 的整数。");
        return new(limit, amount, chance);
    }
}
