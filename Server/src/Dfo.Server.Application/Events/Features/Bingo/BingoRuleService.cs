using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed record BingoParameters(int BoxDropPercent);

internal sealed class BingoRuleService(IDungeonDefinitionSource dungeons)
{
    private const string BoxDropPercent = "boxDropPercent";

    // Stored configurations may still carry the removed chat board's settings; reading ignores them.
    private static readonly ImmutableArray<string> RetiredParameters = ["dailyCubes", "goldPerLine"];

    private static BingoParameters Default { get; } = new(5);
    internal static JsonElement DefaultParameters => Serialize(Default);

    internal JsonElement Configure(JsonElement? submitted) =>
        Serialize(submitted is { } value ? Parse(value, stored: false) : Default);

    internal JsonElement Describe(EventConfiguration configuration) => Serialize(Read(configuration));

    internal bool IsEligibleClear(DungeonClearSettled clear) =>
        clear is { IsOrdinaryClear: true, ConsumesFatigue: true, Participated: true };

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

    private static BingoParameters Read(EventConfiguration configuration) =>
        configuration.Parameters is { } value ? Parse(value, stored: true) : Default;

    private static JsonElement Serialize(BingoParameters rules) =>
        JsonSerializer.SerializeToElement(new { boxDropPercent = rules.BoxDropPercent });

    private static BingoParameters Parse(JsonElement value, bool stored)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Invalid();
        var properties = value.EnumerateObject()
            .Where(property => !stored || !RetiredParameters.Contains(property.Name)).ToArray();
        // A stored configuration from before the drop rate existed keeps the default.
        if (stored && properties.Length == 0) return Default;
        if (properties is not [{ Name: BoxDropPercent, Value: { ValueKind: JsonValueKind.Number } box }]
            || !box.TryGetInt32(out var chance) || chance is < 0 or > 100)
            throw Invalid();
        return new(chance);
    }

    private static ArgumentException Invalid() => new("数字揭秘赢好礼的箱子掉率须为 0–100 的整数。");
}
