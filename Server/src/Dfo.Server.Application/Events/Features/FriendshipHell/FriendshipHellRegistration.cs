using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class FriendshipHellRegistration
{
    internal static IServiceCollection AddFriendshipHell(this IServiceCollection services)
    {
        services.AddManagedEvent<FriendshipHellEvent>();
        services.TryAddSingleton<FriendshipHellRuleService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHellEntryOfferSource, FriendshipHellEntryOffer>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonClearRewardContribution, FriendshipHellClearReward>());
        return services;
    }
}
