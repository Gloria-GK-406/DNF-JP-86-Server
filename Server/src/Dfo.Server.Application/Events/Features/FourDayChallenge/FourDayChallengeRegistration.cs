using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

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
