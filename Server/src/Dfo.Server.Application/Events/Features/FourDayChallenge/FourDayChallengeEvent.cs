using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class FourDayChallengeEvent(FourDayChallengeRuleService rules, IFourDayChallengePersistence progress)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck,
    IManagedEventConfigurationConstraint
{
    internal const int RoundDays = 4;
    private const int MaxDurationDays = RoundDays * 7;

    public static ManagedEventDefinition Definition { get; } = new(220, "four-day-challenge",
        new(0, "initial", false, "四天一挑战", "四天一挑战", "每四天可选一个目标，账号角色共享进度。", "", "", null, null),
        SupportsNewSeason: true)
    {
        DefaultNewSeasonDurationDays = MaxDurationDays,
    };

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "choice and focus event/0/0")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        configuration is { StartsAt: { } start, EndsAt: { } end } && !FitsSeasonLength(start, end)
            ? ValueTask.FromResult(new ManagedEventAvailability("四天一挑战最多七轮（28 天）。"))
            : rules.CheckRewardsAsync(configuration.State, prepareState, ct);

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if (!FitsSeasonLength(startsAt, endsAt))
            throw new ArgumentException("四天一挑战最多七轮（28 天）。");
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt) && await progress.HasProgressAsync(current.SeasonId, ct))
            throw new ArgumentException("已有玩家选过目标，请新建期次以修改起止时间。");
    }

    private static bool FitsSeasonLength(DateTimeOffset start, DateTimeOffset end) =>
        end - start <= TimeSpan.FromDays(MaxDurationDays);
}

internal sealed class FourDayChallengeRuleService(IFourDayChallengeDefinitionSource source,
    IItemPlacementRuleService items, IDungeonDefinitionSource dungeons)
{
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

internal static class FourDayChallengeRegistration
{
    internal static IServiceCollection AddFourDayChallenge(this IServiceCollection services)
    {
        services.AddManagedEvent<FourDayChallengeEvent>();
        services.AddSingleton<FourDayChallengeRuleService>();
        services.AddSingleton<IFourDayChallengeDomainService, FourDayChallengeDomainService>();
        return services;
    }
}
