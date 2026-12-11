using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class MahjongRegistration
{
    internal static IServiceCollection AddMahjong(this IServiceCollection services)
    {
        services.TryAddSingleton<MahjongRuleService>();
        services.TryAddSingleton<IMahjongDomainService, MahjongDomainService>();
        services.AddNpcShopParticipant<IMahjongDomainService>([MahjongRuleService.TableNpc], [],
            (mahjong, visit, ct) => mahjong.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEvent<MahjongEvent>();
        services.AddManagedEventClearProgress<MahjongEvent, MahjongClearSubscriber>();
        return services;
    }
}
