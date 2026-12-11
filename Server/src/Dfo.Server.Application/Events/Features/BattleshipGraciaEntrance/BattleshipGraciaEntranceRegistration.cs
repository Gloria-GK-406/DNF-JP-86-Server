using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class BattleshipGraciaEntranceRegistration
{
    internal static IServiceCollection AddBattleshipGraciaEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<BattleshipGraciaEvent>();
        return services;
    }
}
