using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

public sealed class DailyAttendanceEvent(IDailyAttendancePersistence progress, DailyAttendanceRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    public const string ClaimRefreshKind = "claim";

    public static ManagedEventDefinition Definition { get; } = new(2370, "daily-attendance",
        new(0, "initial", false, "随时出席", "随时出席", "每天通关推荐地下城两次，日奖自动发送，累计奖通过活动窗口领取。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { ClientSettings = [DailyAttendanceRuleService.RequiredClears] }];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState,
        CancellationToken ct)
    {
        var (definition, error) = await rules.ReadAsync(configuration.State, ct);
        return new(error, prepareState && definition is not null ? JsonSerializer.SerializeToElement(definition) : null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(Definition.EventId, current.SeasonId, ct))
            throw new ArgumentException("已有签到进度的期次不能改期，请创建新期次。");
    }
}

public sealed class DailyAttendanceRuleService(IDailyAttendanceDefinitionSource source, IItemPlacementRuleService items,
    IDungeonDefinitionSource dungeons)
{
    internal const int RequiredClears = 2;
    internal const int MinimumLevel = 17;
    internal const int MaximumDays = 28;

    internal async ValueTask<bool> IsRecommendedAsync(int dungeon, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeon, ct) is { } definition && DungeonRecommendation.IsRecommended(definition, level);

    internal async ValueTask<(DailyAttendanceDefinition? Definition, string? Error)> ReadAsync(JsonElement? frozen,
        CancellationToken ct)
    {
        try
        {
            var definition = await source.ReadAsync(ct);
            if (!definition.DailyRewards.Select(reward => reward.AttendanceNo).SequenceEqual(Enumerable.Range(0, MaximumDays))
                || !definition.CumulativeRewards.Select(reward => reward.AttendanceNo).SequenceEqual(new[] { 5, 15, 20 }))
                throw new InvalidDataException("随时出席需要 28 个日奖位，以及 5、15、20 天累计奖励。");

            var rewards = definition.DailyRewards.Concat(definition.CumulativeRewards).ToArray();
            if (rewards.Any(reward => reward.ItemId <= 0 || reward.Count <= 0))
                throw new InvalidDataException("随时出席包含无效的奖励或数量。");
            foreach (var itemId in rewards.Select(reward => reward.ItemId).Distinct())
            {
                var placement = await items.PlacementForAsync(itemId, ct);
                if (placement?.WorldClass != ItemWorldClass.Interchangeable)
                    throw new InvalidDataException($"随时出席奖励 {itemId} 不是可邮寄的堆叠物品。");
            }

            if (frozen is { } saved && saved.GetRawText() != JsonSerializer.Serialize(definition))
                return (null, "本期随时出席奖表已改变，请恢复原规则或创建新期次。");
            return (definition, null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return (null, error.Message);
        }
    }
}

internal static class DailyAttendanceRegistration
{
    internal static void AddDailyAttendance(this IServiceCollection services)
    {
        services.AddManagedEvent<DailyAttendanceEvent>();
        services.TryAddSingleton<DailyAttendanceRuleService>();
        services.TryAddSingleton<IDailyAttendanceDomainService, DailyAttendanceDomainService>();
    }
}
