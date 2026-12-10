using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class FishingRuleService(FishingRuleOptions options, IPackageOpeningDefinitionSource content,
    IPackageOpeningRuleService rolls, IItemPlacementRuleService placements)
{
    private const int CanItem = 490003474;
    private const int RareBag = 490003466;
    private const int NoCatch = 10002589;
    private const int MusicBox = 10002928;
    private const int FirstPool = 490003475;

    internal static readonly TimeSpan OnlineSampleInterval = TimeSpan.FromSeconds(10);
    private static readonly int[] Milestones = [900, 1800, 3600];
    private static readonly int[] BaitAmounts = [15, 10, 5];
    private static ImmutableArray<int> Baits { get; } = [490003446, 490003447, 490003448];
    private static ImmutableArray<int> NativeBaits { get; } = [.. Baits, 490003449];
    private static ImmutableArray<int> Catches { get; } = [490003474, 490003451, 490003452, 490003453, 490003454];
    private static readonly int[][] CatchThresholds = [[25, 90, 100, 100, 100], [20, 60, 90, 100, 100], [15, 40, 70, 95, 100]];

    internal bool Native => options.Native;
    internal int MinimumLevel => options.MinimumLevel;
    internal bool MeetsLevel(int level) => level >= options.MinimumLevel;
    internal bool IsChatTown(TownAreaKey? area) => area is { Instance: 0 } current && current.TownId == options.TownId;
    internal static bool IsPondArea(TownAreaKey? area) => area is
        { TownId: FishingTownNpcRuleService.TownId, AreaId: FishingTownNpcRuleService.AreaId, Instance: 0 };

    internal static bool IsFishingShop(int npcId, int? shopId) =>
        npcId == FishingTownNpcRuleService.MerchantNpcId || shopId == FishingTownNpcRuleService.MerchantShopId;

    internal static bool IsFishingMerchant(int npcId, int? shopId) =>
        npcId == FishingTownNpcRuleService.MerchantNpcId && (shopId is null || shopId == FishingTownNpcRuleService.MerchantShopId);

    internal static bool IsPondBaitSlot(BusinessSlot slot) => slot.Space.IsCarriedItemSpace();

    internal bool CanSettlePond(FishingNativeDay state, DateTimeOffset now) =>
        state.LastCatch is not { } last || (now - last).TotalSeconds >= options.WaitSeconds;

    internal static ImmutableArray<ItemDeliveryGrant> StarterBait() =>
        [.. Baits.Select(item => new ItemDeliveryGrant(item, 1))];

    internal static FishingNativeDay SampleOnline(FishingNativeDay state, string session, DateTimeOffset now)
    {
        if (state.Claimed >= Milestones.Length) return state;
        var seconds = now.ToUnixTimeSeconds();
        if (seconds <= state.SampleAt) return state;
        var delta = seconds - state.SampleAt;
        var credited = state.SampleSession == session && delta <= 30 ? (int)delta : 0;
        return state with
        {
            SampleSession = session,
            SampleAt = seconds,
            OnlineSeconds = Math.Min(Milestones[^1], state.OnlineSeconds + credited),
        };
    }

    internal static FishingBaitView ProjectBait(FishingNativeDay state)
    {
        if (state.Claimed >= Milestones.Length) return new(false, 0, -1);
        var start = state.Claimed == 0 ? 0 : Milestones[state.Claimed - 1];
        var elapsed = Math.Clamp(state.OnlineSeconds - start, 0, Milestones[state.Claimed] - start);
        return new(state.OnlineSeconds >= Milestones[state.Claimed], (uint)elapsed, (sbyte)state.Claimed);
    }

    internal static (FishingNativeDay Next, ItemDeliveryGrant Reward)? PlanBaitClaim(FishingNativeDay state) =>
        ProjectBait(state).Ready
            ? (state with { Claimed = state.Claimed + 1 },
                new(Baits[state.Claimed], BaitAmounts[state.Claimed]))
            : null;

    internal int WaitSeconds => options.WaitSeconds;
    internal int ReelSeconds => options.ReelSeconds;
    internal (DateTimeOffset Ready, DateTimeOffset Ends) ChatCastWindow(DateTimeOffset now)
    {
        var ready = now.AddSeconds(options.WaitSeconds);
        return (ready, ready.AddSeconds(options.ReelSeconds));
    }
    internal int DailyAttempts => options.DailyAttempts;
    internal bool CanCastToday(FishingDay state) => state.Attempts < options.DailyAttempts;
    internal ItemDeliveryGrant DailyChatBait() => new(Baits[0], options.DailyBait);
    internal static int? ChatBaitId(int tier) =>
        tier >= 1 && tier <= Baits.Length ? Baits[tier - 1] : null;
    internal static int ChatCatch(int tier, int roll) => Catches[Array.FindIndex(CatchThresholds[tier - 1], threshold => roll < threshold)];
    internal static IReadOnlyList<int> ChatCatches => Catches;
    internal (int Cost, ItemDeliveryGrant Reward)? PlanChatExchange(int tier) =>
        tier is 2 or 3 && ChatBaitId(tier) is { } bait
            ? (options.ExchangeCost * (tier - 1), new(bait, options.ExchangeBait))
            : null;

    private static bool IsUsablePondBait(ItemSnapshot bait, DateTimeOffset now) =>
        bait is { IsPile: true, Count: > 0, IsMirror: false, EquipmentLockId: 0, SortLockFlag: 0 }
        && !bait.Lifetime.IsExpired(now);

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        DateTimeOffset now, CancellationToken ct)
    {
        if (!options.IsValid) return new("钓鱼参数超出允许范围。");
        if (Native)
        {
            for (var tier = 0; tier < NativeBaits.Length; tier++)
                if (await ReadPoolAsync(tier, ct).ConfigureAwait(false) is null)
                    return new($"缺少或不支持钓鱼第 {tier + 1} 档奖池。");
        }
        var itemIds = Native
            ? NativeBaits.Concat(Catches).Append(RareBag)
            : Baits.Concat(Catches);
        foreach (var id in itemIds)
        {
            var placement = await placements.PlacementForAsync(id, ct);
            if (placement is null || placement.WorldClass != ItemWorldClass.Interchangeable
                || !placement.Destination.Space.IsCarriedItemSpace())
                return new($"钓鱼道具 {id} 缺少普通背包模板。");
            if (ItemLifetime.At(placement.Lifetime.AbsoluteExpiration).IsExpired(now))
                return new($"钓鱼道具 {id} 已超过内容档案规定的期限。");
        }
        return new(null);
    }

    private async ValueTask<OpeningPackageDefinition?> ReadPoolAsync(int tier, CancellationToken ct)
    {
        var pool = await content.GetAsync(FirstPool + tier, ct).ConfigureAwait(false);
        if (pool is not { Kind: OpeningPackageKind.Package, Diagnostics.IsEmpty: true, FixedRewards.IsEmpty: true }
            || pool.Pools.Length != (tier < 2 ? 2 : 3)
            || !Valid(pool.Pools[0], item => item == CanItem || item == MusicBox)
            || !Valid(pool.Pools[1], item => item == NoCatch || Catches.Skip(1).Contains(item))
            || (pool.Pools.Length == 3 && !Valid(pool.Pools[2], item => item == NoCatch || item == RareBag)))
            return null;
        return pool;
    }

    internal async ValueTask<ImmutableArray<ItemDeliveryGrant>> PreparePondRewardsAsync(
        ItemSnapshot bait, DateTimeOffset now, int seed, CancellationToken ct)
    {
        if (!IsUsablePondBait(bait, now))
            return [];
        var tier = NativeBaits.IndexOf(bait.ItemId);
        if (tier < 0 || await ReadPoolAsync(tier, ct).ConfigureAwait(false) is not { } pool)
            return [];

        // The same-period announcement promises a can; the first PVF group also references
        // a client-side music-box effect, not an inventory item. Leave that effect disabled.
        var items = rolls.Roll(pool with { Pools = pool.Pools.RemoveAt(0) }, OpeningDraw.Plain, seed);
        return [new(CanItem, 1), .. items.Where(reward => reward.ItemId != NoCatch)
            .Select(reward => new ItemDeliveryGrant(reward.ItemId, reward.Count))];
    }

    internal static string CatchName(int itemId) => itemId switch
    {
        490003474 => "易拉罐",
        490003451 => "青花鱼",
        490003452 => "黑鲷",
        490003453 => "鲨鱼",
        490003454 => "鲸鲨",
        _ => throw new ArgumentOutOfRangeException(nameof(itemId)),
    };

    private static bool Valid(OpeningRewardPool pool, Func<int, bool> known) =>
        pool is { Draws: 1, Job: null } && !pool.Choices.IsEmpty
        && pool.Choices.All(choice => choice.Weight > 0 && choice.Reward.Count == 1 && known(choice.Reward.ItemId));
}

internal sealed record FishingRuleOptions(int TownId, int MinimumLevel, int WaitSeconds, int ReelSeconds, int DailyBait,
    int DailyAttempts, int ExchangeCost, int ExchangeBait, bool Native)
{
    internal bool IsValid => TownId is > 0 and < 255 && MinimumLevel is > 0 and <= 86
        && WaitSeconds is >= 1 and <= 60 && ReelSeconds is >= 5 and <= 120
        && DailyBait is >= 1 and <= 50 && DailyAttempts is >= 1 and <= 200
        && ExchangeCost is >= 2 and <= 50 && ExchangeBait > 0 && ExchangeBait < ExchangeCost;
}
