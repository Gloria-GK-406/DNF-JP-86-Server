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
    private static readonly ImmutableArray<int> Milestones = [900, 1800, 3600];
    private static readonly ImmutableArray<int> BaitAmounts = [15, 10, 5];
    private static ImmutableArray<int> Baits { get; } = [490003446, 490003447, 490003448];
    private static ImmutableArray<int> PondBaits { get; } = [.. Baits, 490003449];
    private static ImmutableArray<int> Catches { get; } = [490003474, 490003451, 490003452, 490003453, 490003454];

    internal bool MeetsLevel(int level) => level >= options.MinimumLevel;
    internal static bool IsPondArea(TownAreaKey? area) => area is
        { TownId: FishingTownNpcRuleService.TownId, AreaId: FishingTownNpcRuleService.AreaId, Instance: 0 };

    internal static bool IsFishingShop(int npcId, int? shopId) =>
        npcId == FishingTownNpcRuleService.MerchantNpcId || shopId == FishingTownNpcRuleService.MerchantShopId;

    internal static bool IsFishingMerchant(int npcId, int? shopId) =>
        npcId == FishingTownNpcRuleService.MerchantNpcId && (shopId is null || shopId == FishingTownNpcRuleService.MerchantShopId);

    internal static bool IsPondBaitSlot(BusinessSlot slot) => slot.Space.IsCarriedItemSpace();

    internal bool CanSettlePond(FishingDay state, DateTimeOffset now) =>
        state.LastCatch is not { } last || (now - last).TotalSeconds >= options.WaitSeconds;

    internal static ImmutableArray<ItemDeliveryGrant> StarterBait() =>
        [.. Baits.Select(item => new ItemDeliveryGrant(item, 1))];

    internal static FishingDay SampleOnline(FishingDay state, string session, DateTimeOffset now)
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

    internal static FishingBaitView ProjectBait(FishingDay state)
    {
        if (state.Claimed >= Milestones.Length) return new(false, 0, -1);
        var start = state.Claimed == 0 ? 0 : Milestones[state.Claimed - 1];
        var elapsed = Math.Clamp(state.OnlineSeconds - start, 0, Milestones[state.Claimed] - start);
        return new(state.OnlineSeconds >= Milestones[state.Claimed], (uint)elapsed, (sbyte)state.Claimed);
    }

    internal static (FishingDay Next, ItemDeliveryGrant Reward)? PlanBaitClaim(FishingDay state) =>
        ProjectBait(state).Ready
            ? (state with { Claimed = state.Claimed + 1 },
                new(Baits[state.Claimed], BaitAmounts[state.Claimed]))
            : null;

    private static bool IsUsablePondBait(ItemSnapshot bait, DateTimeOffset now) =>
        bait is { IsPile: true, Count: > 0, IsMirror: false, EquipmentLockId: 0, SortLockFlag: 0 }
        && !bait.Lifetime.IsExpired(now);

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        DateTimeOffset now, CancellationToken ct)
    {
        if (!options.IsValid) return new("钓鱼参数超出允许范围。");
        for (var tier = 0; tier < PondBaits.Length; tier++)
            if (await ReadPoolAsync(tier, ct).ConfigureAwait(false) is null)
                return new($"缺少或不支持钓鱼第 {tier + 1} 档奖池。");
        foreach (var id in PondBaits.Concat(Catches).Append(RareBag))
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
        var tier = PondBaits.IndexOf(bait.ItemId);
        if (tier < 0 || await ReadPoolAsync(tier, ct).ConfigureAwait(false) is not { } pool)
            return [];

        // The same-period announcement promises a can; the first PVF group also references
        // a client-side music-box effect, not an inventory item. Leave that effect disabled.
        var items = rolls.Roll(pool with { Pools = pool.Pools.RemoveAt(0) }, OpeningDraw.Plain, seed);
        return [new(CanItem, 1), .. items.Where(reward => reward.ItemId != NoCatch)
            .Select(reward => new ItemDeliveryGrant(reward.ItemId, reward.Count))];
    }

    private static bool Valid(OpeningRewardPool pool, Func<int, bool> known) =>
        pool is { Draws: 1, Job: null } && !pool.Choices.IsEmpty
        && pool.Choices.All(choice => choice.Weight > 0 && choice.Reward.Count == 1 && known(choice.Reward.ItemId));
}

internal sealed record FishingRuleOptions(int MinimumLevel, int WaitSeconds)
{
    internal bool IsValid => MinimumLevel is > 0 and <= 86 && WaitSeconds is >= 1 and <= 60;
}
