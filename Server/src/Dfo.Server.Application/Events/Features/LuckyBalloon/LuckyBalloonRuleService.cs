using System.Collections.Immutable;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonRuleService(IDungeonDefinitionSource dungeons, IDailyResetRuleService reset,
    ITownDefinitionSource towns)
{
    private const int EntranceNpcId = 20175;
    private const int FirstDartItemId = 490002058;
    private const int DartColorCount = 4;

    internal bool CanDrawBox(MonsterDropContext context) =>
        context.AllowsActivityMonsterDrops && context.RandomDropCount != 0 && context.MonsterRank is >= 0 and <= 3;

    internal RolledDrop? RollBox(MonsterDropContext context, EventConfiguration configuration)
    {
        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        var percent = context.MonsterRank switch
        {
            3 => parameters.BossBoxPercent,
            1 or 2 => parameters.EliteBoxPercent,
            _ => parameters.MonsterBoxPercent,
        };
        var random = new DropRandom(DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y,
            context.ActorSequence) ^ 0x4241_4C4C_4F4F_4E38UL);
        return random.Next(100) <= percent
            ? new(BoxItemId, 1, DropRarity.Uncommon, DropItemKind.Stackable)
            : null;
    }

    internal int BoxItemId => 490002057;

    internal bool OwnsBox(int itemId) => itemId == BoxItemId;

    internal ItemReference? SelectCarriedBox(IReadOnlyList<ItemReference>? boxes, DateTimeOffset at) =>
        boxes?.FirstOrDefault(item => item.BusinessSlot.HasValue && IsUsableBox(item, at));

    internal bool IsUsableBox(ItemReference item, DateTimeOffset at) =>
        item.IsPile && item.Count > 0 && !item.Snapshot.Lifetime.IsExpired(at);

    internal bool CanOpenBox(LuckyBalloonProgress current, EventConfiguration configuration) =>
        current.BoxesOpened < LuckyBalloonParameters.Parse(configuration.Parameters).DailyBoxLimit;

    internal OpeningReward DrawDart(int seed) => new(FirstDartItemId + new Random(seed).Next(DartColorCount), 1);

    internal bool OwnsShop(int npcId) => npcId == LuckyBalloonEvent.ShopNpcId;

    internal bool CanRecordClear(LuckyBalloonProgress current, EventConfiguration configuration) =>
        current.WeeklyClears < LuckyBalloonEvent.WeeklyResetLimit * LuckyBalloonParameters.Parse(configuration.Parameters).ClearsPerReset;

    internal bool CanReset(LuckyBalloonProgress current, LuckyBalloonState state) =>
        current.Resets < state.WeeklyResetLimit && current.WeeklyClears >= (current.Resets + 1) * state.ClearsPerReset
        && current.Popped != 0;

    internal bool IsDartColor(int color) => color is >= 0 and < DartColorCount;

    internal ItemDeliveryGrant ColorReward(int completed, EventConfiguration configuration)
    {
        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        return new(parameters.RewardItemId, checked(completed * parameters.RewardCountPerColor));
    }

    internal ItemReference[][] GroupCarriedDarts(IReadOnlyList<ItemReference> items, DateTimeOffset at)
    {
        var darts = items.Where(item => IsDartColor(item.ItemId - FirstDartItemId) && IsUsableDart(item, at))
            .ToLookup(item => item.ItemId - FirstDartItemId);
        return [.. Enumerable.Range(0, DartColorCount).Select(color => darts[color].ToArray())];
    }

    internal ImmutableArray<int> DartBalances(LuckyBalloonProgress current, ItemReference[][] carried) =>
        [.. current.Darts.Select((legacy, color) => legacy + carried[color].Sum(item => item.Count))];

    internal LuckyBalloonState Snapshot(AccountId account, EventConfiguration configuration, LuckyBalloonProgress current,
        ImmutableArray<int> darts, LuckyBalloonBoard? board = null) =>
        new(darts, (board ?? new(account, configuration.SeasonId, current.Week, current.Resets)).Cells(current.Popped),
            current.WeeklyClears, current.Resets, LuckyBalloonParameters.Parse(configuration.Parameters).ClearsPerReset,
            LuckyBalloonEvent.WeeklyResetLimit);

    private static bool IsUsableDart(ItemReference item, DateTimeOffset at)
    {
        var snapshot = item.Snapshot;
        return item.BusinessSlot is { Space: BusinessInventorySpace.Material }
            && snapshot.IsPile && snapshot.Count > 0 && !snapshot.IsMirror && snapshot.EquipmentLockId == 0
            && !snapshot.Lifetime.IsExpired(at);
    }

    internal async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadEntranceNpcsAsync(byte townId, byte areaId, CancellationToken ct)
    {
        var town = await towns.GetAsync(townId, ct).ConfigureAwait(false);
        if (town?.AreaAt(areaId) is not { Kind: TownAreaKind.Gate } area)
            return [];

        var path = area.MapPath.Replace('\\', '/');
        var fileNameStart = path.LastIndexOf('/') + 1;
        var staticNpcs = new HashSet<int>();
        // The unqualified lookup only reports NPCs shared by both variants when the base map is absent.
        foreach (var variant in new[] { path, path.Insert(fileNameStart, "(r)"), path.Insert(fileNameStart, "(f)") })
        {
            staticNpcs.UnionWith(await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false));
        }
        List<TownNpcPlacement> placements = [];
        if (!staticNpcs.Contains(EntranceNpcId))
            placements.Add(new(townId, areaId, new(710, 300) { NpcId = EntranceNpcId }, FacesLeft: true));
        if (!staticNpcs.Contains(LuckyBalloonEvent.ShopNpcId))
            placements.Add(new(townId, areaId, new(365, 290) { NpcId = LuckyBalloonEvent.ShopNpcId }, FacesLeft: false));
        return placements;
    }

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal LuckyBalloonProgress CurrentProgress(LuckyBalloonProgress? current, DateTimeOffset at)
    {
        var day = reset.PeriodStart(at).ToOffset(IDailyResetRuleService.BusinessOffset);
        var dayStart = day.ToUnixTimeSeconds();
        var daysSinceThursday = (7 + (int)day.DayOfWeek - (int)DayOfWeek.Thursday) % 7;
        var weekStart = day.AddDays(-daysSinceThursday).ToUnixTimeSeconds();
        if (current is null) return new(dayStart, weekStart, 0, 0, 0, [0, 0, 0, 0], 0);
        if (current.Week != weekStart)
            current = current with { Week = weekStart, WeeklyClears = 0, Resets = 0, Popped = 0 };
        if (current.Day != dayStart)
            current = current with { Day = dayStart, BoxesOpened = 0, Darts = [0, 0, 0, 0] };
        return current;
    }
}
