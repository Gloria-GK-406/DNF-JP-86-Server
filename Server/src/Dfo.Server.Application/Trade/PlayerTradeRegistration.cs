using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Sessions.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Trade;

/// <summary>What the player trade domain registers; called once from <see cref="ApplicationModule"/>.</summary>
internal static class PlayerTradeRegistration
{
    internal static IServiceCollection AddPlayerTrade(this IServiceCollection services)
    {
        services.TryAddSingleton<PlayerTradeAssets>();
        services.TryAddSingleton<IPlayerGiftDomainService>(provider => provider.GetRequiredService<PlayerTradeAssets>());
        // One negotiation owner behind its domain face and the town move it ends trades on.
        services.TryAddSingleton<PlayerTradeDomainService>();
        services.TryAddSingleton<IPlayerTradeDomainService>(provider => provider.GetRequiredService<PlayerTradeDomainService>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITownAreaChangeObserver, PlayerTradeDomainService>(
            provider => provider.GetRequiredService<PlayerTradeDomainService>()));
        services.AddSessionDepartureParticipant<PlayerTradeDepartureParticipant>();
        return services;
    }
}
