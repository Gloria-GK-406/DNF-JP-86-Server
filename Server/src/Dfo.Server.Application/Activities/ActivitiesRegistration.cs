using Dfo.Server.Abstractions.Activities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Activities;

/// <summary>What the activity domain registers; called once from <see cref="ApplicationModule"/>.</summary>
internal static class ActivitiesRegistration
{
    internal static IServiceCollection AddActivities(this IServiceCollection services)
    {
        services.TryAddSingleton<CharacterActivityStore>();
        services.TryAddSingleton<CharacterActivityReading>();
        services.TryAddSingleton<ICharacterActivityQuery, CharacterActivityQuery>();
        services.TryAddSingleton<ICharacterActivityAdmission, CharacterActivityAdmission>();
        // The party commands' admission is a service of its own: the party contract names no session.
        services.TryAddSingleton<IPartyAdmissionDomainService, PartyAdmissionDomainService>();
        return services;
    }
}
