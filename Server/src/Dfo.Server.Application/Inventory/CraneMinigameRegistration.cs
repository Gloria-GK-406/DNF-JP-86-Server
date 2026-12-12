using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Sessions.Lifecycle;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Inventory;

internal static class CraneMinigameRegistration
{
    internal static IServiceCollection AddCraneMinigame(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(new CraneMinigameOptions(
            configuration.GetValue<bool>("CraneMinigame:Enabled"),
            configuration.GetValue<byte>("CraneMinigame:ExchangeIndex")));
        services.TryAddSingleton<CraneMinigameRuleService>();
        services.TryAddSingleton<ICraneExchangeRuleService>(p => p.GetRequiredService<CraneMinigameRuleService>());
        services.AddSingleton<INpcShopParticipant, CraneShopParticipant>();
        services.TryAddSingleton<CraneMinigameDomainService>();
        services.TryAddSingleton<ICraneMinigameDomainService>(p => p.GetRequiredService<CraneMinigameDomainService>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITownAreaChangeObserver, CraneMinigameDomainService>(
            p => p.GetRequiredService<CraneMinigameDomainService>()));
        services.AddSessionDepartureParticipant<CraneMinigameDepartureParticipant>();
        return services;
    }
}
