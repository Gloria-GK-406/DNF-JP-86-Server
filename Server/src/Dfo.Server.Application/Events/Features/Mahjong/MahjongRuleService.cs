using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class MahjongRuleService(IMahjongDefinitionSource source, IDungeonDefinitionSource dungeons,
    IItemPlacementRuleService items, ITownDefinitionSource towns, INpcShopDefinitionSource shops)
{
    internal const int TableNpc = 20066;
    private const int TableShop = 1236;
    private const string PlazaMap = "town/underfoot/underfoot_event.map";
    private static readonly JsonSerializerOptions ParametersOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal static JsonElement ConfigureParameters(JsonElement? submitted)
    {
        try
        {
            return JsonSerializer.SerializeToElement(ReadSettings(submitted), ParametersOptions);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("麻将参数仅接受布尔字段 promptWindow 和 awardTickets。", ex);
        }
    }

    private static MahjongSettings ReadSettings(JsonElement? parameters) =>
        parameters is { } value ? value.Deserialize<MahjongSettings>(ParametersOptions)
            ?? throw new JsonException("Missing Mahjong settings.") : new();

    internal static MahjongSeason? ReadSeason(EventConfiguration configuration) =>
        configuration.State is { } frozen
            ? new(configuration.SeasonId, ReadFrozenDefinition(frozen), ReadSettings(configuration.Parameters))
            : null;

    private static MahjongDefinition ReadFrozenDefinition(JsonElement frozen) =>
        frozen.Deserialize<MahjongDefinition>() ?? throw new InvalidDataException("麻将活动规则不可用。");

    internal async ValueTask<bool> HasPlazaAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (townId != 2) return false;
        var town = await towns.GetAsync(townId, ct).ConfigureAwait(false);
        return town?.AreaAt(areaId) is { } area
            && area.MapPath.Replace('\\', '/').Equals(PlazaMap, StringComparison.OrdinalIgnoreCase)
            && await shops.GetShopAsync(TableNpc, ct).ConfigureAwait(false) is { ShopId: TableShop };
    }

    internal static TownNpcPlacement TableAt(byte town, byte area) =>
        new(town, area, new(1486, 435) { NpcId = TableNpc }, FacesLeft: true);

    internal async ValueTask<MahjongDefinition> LoadAsync(EventConfiguration configuration, CancellationToken ct)
    {
        _ = ReadSettings(configuration.Parameters);
        if (configuration.State is { } frozen)
            return ReadFrozenDefinition(frozen);

        var definition = await source.ReadAsync(ct).ConfigureAwait(false);
        if (definition.MinimumLevel <= 0 || definition.MaximumAttempts is < 1 or > 255
            || definition.ClearsPerAttempt is < 1 or > 100 || definition.Rounds.Length is < 1 or > 4
            || definition.Rounds.Any(round => round.Groups is < 1 or > 4 || round.Exchanges is < 1 or > 95
                || round.RewardItem <= 0 || round.RewardCount <= 0))
            throw new InvalidDataException("麻将活动局数、次数或奖励配置无效。");

        foreach (var item in definition.Rounds.Select(round => round.RewardItem).Distinct())
        {
            if (await items.PlacementForAsync(item, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Interchangeable })
                throw new InvalidDataException($"麻将奖励物品 {item} 无法作为堆叠物品投递。");
        }
        return definition;
    }

    internal static int MinimumLevel(MahjongDefinition definition) => Math.Max(20, definition.MinimumLevel);

    internal static int Attempts(MahjongDefinition definition, MahjongDay state) =>
        Math.Max(0, Math.Min(definition.MaximumAttempts, 1 + state.Clears / definition.ClearsPerAttempt) - state.Spent);

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal static byte[] NewDeck()
    {
        var tiles = Enumerable.Range(1, 3)
            .SelectMany(suit => Enumerable.Range(1, 9).SelectMany(value => Enumerable.Repeat((byte)(suit * 10 + value), 4)))
            .ToArray();
        Random.Shared.Shuffle(tiles);
        return tiles;
    }

    // Each tile belongs to at most one group. The earliest undecided tile can be left unused,
    // paired with the same tile, or used as the low end of a same-suit run.
    internal static (int Count, byte[] Groups) Evaluate(byte[] tiles)
    {
        var sortedSlots = Enumerable.Range(0, tiles.Length).OrderBy(slot => tiles[slot]).ToArray();
        var choices = new Dictionary<int, (int Count, int Match)>();
        var available = (1 << tiles.Length) - 1;
        var maximum = Count(available);
        var markers = new byte[tiles.Length];
        byte group = 1;
        while (available != 0 && group <= 4)
        {
            var match = choices[available].Match;
            if (match == 0)
            {
                available &= available - 1;
                continue;
            }
            available &= ~match;
            for (var bits = match; bits != 0; bits &= bits - 1)
                markers[sortedSlots[BitOperations.TrailingZeroCount((uint)bits)]] = group;
            group++;
        }
        return (maximum, markers);

        int Count(int available)
        {
            if (available == 0) return 0;
            if (choices.TryGetValue(available, out var known)) return known.Count;
            var first = BitOperations.TrailingZeroCount((uint)available);
            var firstBit = 1 << first;
            var remaining = available & ~firstBit;
            var best = Count(remaining);
            var match = 0;
            var tile = tiles[sortedSlots[first]];
            Choose(Find(remaining, tile));
            if (tile % 10 <= 7)
            {
                var next = Find(remaining, tile + 1);
                var last = Find(remaining, tile + 2);
                if (next != 0 && last != 0) Choose(next | last);
            }
            choices.Add(available, (best, match));
            return best;

            void Choose(int extra)
            {
                if (extra == 0) return;
                var candidate = 1 + Count(remaining & ~extra);
                if (candidate <= best) return;
                best = candidate;
                match = firstBit | extra;
            }
        }

        int Find(int available, int tile)
        {
            while (available != 0)
            {
                var bit = 1 << BitOperations.TrailingZeroCount((uint)available);
                if (tiles[sortedSlots[BitOperations.TrailingZeroCount((uint)bit)]] == tile) return bit;
                available &= ~bit;
            }
            return 0;
        }
    }
}

internal sealed record MahjongSeason(string Season, MahjongDefinition Definition, MahjongSettings Settings);
