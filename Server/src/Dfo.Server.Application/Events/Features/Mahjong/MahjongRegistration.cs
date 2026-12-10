using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class MahjongRegistration
{
    internal static void AddMahjong(this IServiceCollection services)
    {
        services.TryAddSingleton<MahjongRuleService>();
        services.TryAddSingleton<IMahjongDomainService, MahjongDomainService>();
        services.AddManagedEvent<MahjongEvent>();
        services.AddManagedEventClearProgress<MahjongEvent, MahjongClearSubscriber>();
    }
}
