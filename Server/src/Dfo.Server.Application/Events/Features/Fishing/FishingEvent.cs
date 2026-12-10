using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class FishingEvent(FishingRules rules, FishingTownNpcRuleService pond,
    FishingPondRewards rewards, IItemPlacementRuleService placements, TimeProvider clock)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution
{
    // GM owns this local identity. The client-visible flag is the one declared in the pond NPC script.
    public static ManagedEventDefinition Definition { get; } = new(60095, "fishing",
        new(0, "initial", false, "钓鱼", "钓鱼", "在活动城镇的区域聊天输入 !fish 查看玩法。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration c) => rules.Native
        ? [Definition.DetailedInfo(c with { Description = "从活动图标领取鱼饵，在暗黑城活动广场的池塘钓鱼。" }, "")
            with { EventId = FishingTownNpcRuleService.VisibilityEventId }]
        : pond.Enabled
        ? [Definition.DetailedInfo(c, ""), Definition.DetailedInfo(c, "") with
            { EventId = FishingTownNpcRuleService.VisibilityEventId, HasDetail = false, StartNotice = "", EndNotice = "" }]
        : [Definition.DetailedInfo(c, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        if (!rules.IsValid) return new("钓鱼参数超出允许范围。");
        var now = clock.GetUtcNow();
        if (rules.Native)
        {
            for (var tier = 0; tier < FishingRules.NativeBaits.Count; tier++)
                if (await rewards.ReadAsync(tier, ct).ConfigureAwait(false) is null)
                    return new($"缺少或不支持钓鱼第 {tier + 1} 档奖池。");
        }
        var itemIds = rules.Native
            ? FishingRules.NativeBaits.Concat(FishingRules.Catches).Append(FishingPondRewards.RareBag)
            : FishingRules.Baits.Concat(FishingRules.Catches);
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
}

internal sealed record FishingRules(int TownId, int MinimumLevel, int WaitSeconds, int ReelSeconds, int DailyBait,
    int DailyAttempts, int ExchangeCost, int ExchangeBait, bool Native)
{
    internal static IReadOnlyList<int> Baits { get; } = [490003446, 490003447, 490003448];
    internal static IReadOnlyList<int> NativeBaits { get; } = [.. Baits, 490003449];
    internal static IReadOnlyList<int> Catches { get; } = [490003474, 490003451, 490003452, 490003453, 490003454];
    private static readonly int[][] CatchThresholds = [[25, 90, 100, 100, 100], [20, 60, 90, 100, 100], [15, 40, 70, 95, 100]];
    internal bool IsValid => TownId is > 0 and < 255 && MinimumLevel is > 0 and <= 86
        && WaitSeconds is >= 1 and <= 60 && ReelSeconds is >= 5 and <= 120
        && DailyBait is >= 1 and <= 50 && DailyAttempts is >= 1 and <= 200
        && ExchangeCost is >= 2 and <= 50 && ExchangeBait > 0 && ExchangeBait < ExchangeCost;

    internal static int Catch(int tier, int roll) => Catches[Array.FindIndex(CatchThresholds[tier - 1], threshold => roll < threshold)];
}

internal static class FishingRegistration
{
    internal static IServiceCollection AddFishing(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Fishing");
        services.TryAddSingleton(new FishingRules(section.GetValue("TownId", 2), section.GetValue("MinimumLevel", 17),
            section.GetValue("WaitSeconds", 3), section.GetValue("ReelSeconds", 30), section.GetValue("DailyBait", 5),
            section.GetValue("DailyAttempts", 20), section.GetValue("ExchangeCost", 3), section.GetValue("ExchangeBait", 1),
            section.GetValue("EnableNative", section.GetValue("EnableTownNpc", false))));
        services.TryAddSingleton(new FishingTownNpcOptions(section.GetValue("EnableTownNpc", section.GetValue("EnableNative", false))));
        services.TryAddSingleton<FishingTownNpcRuleService>();
        services.TryAddSingleton<FishingPondRewards>();
        services.AddManagedEvent<FishingEvent>();
        services.TryAddSingleton<IFishingDomainService, FishingDomainService>();
        services.AddScoped<FishingOnlineTask>();
        services.AddScheduledTask(new(FishingOnlineTask.TaskId,
            new IntervalTaskSchedule(TimeSpan.FromSeconds(10)), typeof(FishingOnlineTask)));
        return services;
    }
}
