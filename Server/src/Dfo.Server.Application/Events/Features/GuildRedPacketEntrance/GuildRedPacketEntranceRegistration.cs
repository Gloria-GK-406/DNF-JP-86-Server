using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GuildRedPacketEntranceRegistration
{
    internal static IServiceCollection AddGuildRedPacketEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<GuildRedPacketEntranceEvent>();
        return services;
    }
}
