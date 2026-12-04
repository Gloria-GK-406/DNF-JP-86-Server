using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class FourDayChallengeRuleService(IFourDayChallengeDefinitionSource source,
    IItemPlacementRuleService items, IDungeonDefinitionSource dungeons)
{
    public FourDayChallengeRule ReadFrozen(JsonElement frozen)
    {
        var rewards = frozen.Deserialize<ImmutableArray<FourDayChallengeReward>>();
        return !rewards.IsDefault ? new(rewards) : throw new InvalidDataException("Missing frozen challenge rules.");
    }

    public async ValueTask<ManagedEventAvailability> CheckRewardsAsync(JsonElement? frozen, bool prepareState, CancellationToken ct)
    {
        if (!prepareState && frozen is not null) return new(null);

        try
        {
            var rewards = (await source.ReadAsync(ct)).OrderBy(reward => reward.Id).ToArray();
            if (!rewards.Select(reward => (int)reward.Id).SequenceEqual(Enumerable.Range(1, 11)))
                return new("四天一挑战奖励编号必须为 1 到 11。");
            foreach (var reward in rewards)
            {
                var expectedKind = reward.Id switch
                {
                    <= 4 => FourDayChallengeKind.RecommendedClears,
                    <= 7 => FourDayChallengeKind.EarnedExperience,
                    _ => FourDayChallengeKind.Cumulative,
                };
                if (reward.Kind != expectedKind || reward.Count <= 0 || reward.ItemId <= 0 || reward.Required <= 0
                    || (reward.Id >= 8 && reward.Required != reward.Id - 4)
                    || (await items.PlacementForAsync(reward.ItemId, ct))?.WorldClass != ItemWorldClass.Interchangeable)
                    return new($"四天一挑战奖励 {reward.Id} 的条件或附件不可用。");
            }
            var state = JsonSerializer.SerializeToElement(rewards);
            if (frozen is { } saved && !JsonElement.DeepEquals(saved, state))
                return new("本期次 PVF 奖励已改变，请恢复原规则或新建期次。");
            return new(null, prepareState ? state : null);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or OverflowException or InvalidOperationException)
        {
            return new(error.Message);
        }
    }

    public async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct) is { } dungeon && DungeonRecommendation.IsRecommended(dungeon, level);
}

internal sealed class FourDayChallengeRule(ImmutableArray<FourDayChallengeReward> rewards)
{
    internal const int RoundDays = 4;
    private const uint OrdinaryRewardMask = 0x7F;

    public static int RoundAt(DateTimeOffset start, DateTimeOffset at) =>
        (int)((at - start).Ticks / TimeSpan.FromDays(RoundDays).Ticks);

    public bool CanSelect(FourDayChallengeProgress progress, byte id) =>
        progress.Selected == 0 && Reward(id) is { Kind: not FourDayChallengeKind.Cumulative }
        && !IsClaimed(progress, id);

    public Claim? DecideClaim(FourDayChallengeProgress progress, byte id)
    {
        if (Reward(id) is not { } reward || IsClaimed(progress, id)) return null;
        var eligible = reward.Kind == FourDayChallengeKind.Cumulative
            ? BitOperations.PopCount(progress.Claimed & OrdinaryRewardMask) >= reward.Required
            : progress.Selected == id && progress.Progress >= reward.Required;
        if (!eligible) return null;
        return new(progress with { Claimed = progress.Claimed | Bit(id) }, new(reward.ItemId, reward.Count));
    }

    public FourDayChallengeProgress? Advance(FourDayChallengeProgress progress, FourDayChallengeKind kind, uint amount)
    {
        if (Reward(progress.Selected) is not { } reward || reward.Kind != kind
            || progress.Progress >= reward.Required || IsClaimed(progress, progress.Selected)) return null;
        return progress with { Progress = (int)Math.Min((long)progress.Progress + amount, reward.Required) };
    }

    private FourDayChallengeReward? Reward(byte id) => id > 0 && id <= rewards.Length ? rewards[id - 1] : null;
    private static bool IsClaimed(FourDayChallengeProgress progress, byte id) => (progress.Claimed & Bit(id)) != 0;
    private static uint Bit(byte id) => 1u << (id - 1);

    internal readonly record struct Claim(FourDayChallengeProgress Progress, ItemDeliveryGrant Grant);
}
