using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class FourDayChallengeEvent(FourDayChallengeRuleService rules, IFourDayChallengePersistence progress)
    : IManagedEventDeclaration, IManagedEventActivationCheck,
    IManagedEventConfigurationConstraint
{
    private const int MaxDurationDays = FourDayChallengeRule.RoundDays * 7;

    public static ManagedEventDefinition Definition { get; } = new(IFourDayChallengeDomainService.EventId, "four-day-challenge",
        new(0, "initial", false, "四天一挑战", "四天一挑战", "每四天可选一个目标，账号角色共享进度。", "", "", null, null),
        SupportsNewSeason: true)
    {
        DefaultNewSeasonDurationDays = MaxDurationDays,
        Calendar = [new() { LinkKey = "choice and focus event/0/0" }],
    };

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

internal static class FourDayChallengeRegistration
{
    internal static IServiceCollection AddFourDayChallenge(this IServiceCollection services)
    {
        services.AddManagedEvent<FourDayChallengeEvent>();
        services.AddSingleton<FourDayChallengeRuleService>();
        services.AddSingleton<IFourDayChallengeDomainService, FourDayChallengeDomainService>();
        services.AddSingleton<IExperienceAwardObserver, FourDayChallengeExperience>();
        services.AddManagedEventClearProgress<FourDayChallengeEvent, FourDayChallengeClearSubscriber>();
        return services;
    }
}
