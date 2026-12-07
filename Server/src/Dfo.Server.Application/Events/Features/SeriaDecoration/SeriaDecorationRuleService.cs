using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class SeriaDecorationRuleService(IItemPlacementDefinitionSource definitions, IItemPlacementRuleService placements)
{
    private const int MaterialId = 10000075;
    private const int MaxStage = 9;
    private const int MaterialCount = 1;

    // The old anniversary box points to unlisted hats. These cake hats are registered in dev PVF:
    // the left column has a seven-day usable period, while the right column has no duration.
    private static readonly IReadOnlyDictionary<QuestJobRequirement, (int Limited, int Permanent)> Rewards =
        new Dictionary<QuestJobRequirement, (int, int)>
        {
            [QuestJobRequirement.Swordman] = (101550614, 101550616),
            [QuestJobRequirement.Fighter] = (102550591, 102550593),
            [QuestJobRequirement.Gunner] = (104550604, 104550606),
            [QuestJobRequirement.Mage] = (106550572, 106550574),
            [QuestJobRequirement.Priest] = (108550651, 108550653),
            [QuestJobRequirement.AwakenedGunner] = (105550485, 105550487),
            [QuestJobRequirement.Thief] = (109550441, 109550443),
            [QuestJobRequirement.AwakenedFighter] = (103550352, 103550354),
            [QuestJobRequirement.AwakenedMage] = (107550270, 107550272),
            [QuestJobRequirement.AwakenedSwordman] = (112550158, 112550160),
            [QuestJobRequirement.Knight] = (413550037, 413550039),
        };

    internal async ValueTask<string?> CheckAvailabilityAsync(DateTimeOffset? endsAt, bool prepareState, CancellationToken ct)
    {
        var item = await definitions.GetAsync(MaterialId, ct).ConfigureAwait(false);
        if (item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.Material)
            || item.Lifetime.IsLimited)
            return "当前 PVF 缺少可入包的周年装饰材料。";
        if (endsAt is { } end && end.ToUnixTimeSeconds() > int.MaxValue)
            return "活动结束时间超出材料期限可表达范围。";
        if (!prepareState) return null;
        foreach (var (limited, permanent) in Rewards.Values)
        {
            if (await definitions.GetAsync(limited, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Avatar, Lifetime: { Days: 7, AbsoluteExpiration: 0, DailyDelete: false } }
                || await definitions.GetAsync(permanent, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Avatar, Lifetime.IsLimited: false })
                return $"周年装饰的限时或永久蛋糕帽模板不可用（{limited}/{permanent}）。";
        }
        return null;
    }

    internal SeriaDecorationDailyGrant? PlanDailyGrant(SeriaDecorationProgress progress, long day) =>
        progress.LastGrantDay >= day ? null : new(new(MaterialId, MaterialCount),
            progress with { Issued = Math.Min(MaxStage, progress.Issued + 1), LastGrantDay = day });

    internal SeriaDecorationResult View(SeriaDecorationProgress progress) =>
        new(SeriaDecorationOutcome.Viewed, progress.Stage, StageLimit: MaxStage);

    internal (SeriaDecorationStep? Step, SeriaDecorationResult? Refusal) PlanStep(SeriaDecorationProgress progress, int? expectedStage)
    {
        if (progress.Stage == MaxStage) return (null, new(SeriaDecorationOutcome.Complete, progress.Stage));
        if (expectedStage is { } expected && expected != progress.Stage)
            return (null, new(SeriaDecorationOutcome.StaleStage, progress.Stage, StageLimit: MaxStage));
        if (progress.Stage >= progress.Issued) return (null, new(SeriaDecorationOutcome.MissingMaterial, progress.Stage));
        var nextStage = progress.Stage + 1;
        return (new(nextStage, nextStage == MaxStage), null);
    }

    internal async ValueTask<BusinessInventorySpace?> MaterialSpaceAsync(CancellationToken ct) =>
        (await placements.PlacementForAsync(MaterialId, ct).ConfigureAwait(false))?.Destination.Space;

    internal bool IsMaterial(ItemReference item, long deadline) =>
        item is { ItemId: MaterialId, IsPile: true, Count: >= MaterialCount } && !item.Snapshot.IsMirror
        && item.Snapshot.Lifetime.Deadline == deadline && item.Snapshot.EquipmentLockId == 0;

    internal MaterialCost MaterialCost(BusinessSlot slot) => new(slot, MaterialId, MaterialCount);

    internal SeriaDecorationRewardMail? PlanReward(byte? job, DateTimeOffset now) =>
        job is { } value && Rewards.TryGetValue(CharacterJobFamilies.Resolve(value), out var reward)
            ? new([new(reward.Limited, 1), new(reward.Permanent, 1)], now.AddDays(30))
            : null;
}

internal sealed record SeriaDecorationDailyGrant(ItemDeliveryGrant Item, SeriaDecorationProgress Progress);
internal sealed record SeriaDecorationStep(int Stage, bool Completes);
internal sealed record SeriaDecorationRewardMail(IReadOnlyList<ItemDeliveryGrant> Items, DateTimeOffset ExpiresAt);
