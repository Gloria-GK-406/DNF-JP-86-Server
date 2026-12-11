using Dfo.Server.Application.Administration;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Sessions.Lifecycle;

namespace Dfo.Server.Application.World;

/// <summary>What the World domain registers for Towns; called once from <see cref="ApplicationModule"/>.</summary>
internal static class TownsRegistration
{
    internal static IServiceCollection AddTowns(this IServiceCollection services)
    {
        services.TryAddSingleton<ITutorialRewardRuleService, TutorialRewardRuleService>();
        // Whether a character may stand where they say, and what a tutorial step declares.
        services.TryAddSingleton<ITownMovementDomainService, TownMovementDomainService>();
        services.TryAddSingleton<GuildTravelRuleService>();
        services.TryAddSingleton<NpcFavorRuleService>();
        services.TryAddSingleton<INpcFavorDomainService, NpcFavorDomainService>();
        services.TryAddSingleton<TownAccessRuleTable>();
        services.TryAddSingleton<TownAccessParticipants>();
        services.TryAddSingleton<ITownTransitDomainService, TownTransitDomainService>();
        services.TryAddSingleton<ITutorialRewardDomainService, TutorialRewardDomainService>();
        services.TryAddSingleton<OnlineCharacterLocationDomainService>();
        services.TryAddSingleton<ITownAreaDomainService>(provider =>
            provider.GetRequiredService<OnlineCharacterLocationDomainService>());
        services.TryAddSingleton<ISameChannelDomainService>(provider =>
            provider.GetRequiredService<OnlineCharacterLocationDomainService>());
        services.AddSessionDepartureParticipant<TownPeerDepartureParticipant>();
        return services;
    }
}
