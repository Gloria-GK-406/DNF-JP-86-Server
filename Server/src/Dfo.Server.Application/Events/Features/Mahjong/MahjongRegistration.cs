using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal static class MahjongRegistration
{
    internal static void AddMahjong(this IServiceCollection services)
    {
        services.TryAddSingleton<MahjongRuleService>();
        services.TryAddSingleton<IMahjongDomainService, MahjongDomainService>();
        services.AddNpcShopParticipant<IMahjongDomainService>([MahjongRuleService.TableNpc], [],
            (mahjong, visit, ct) => mahjong.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEvent<MahjongEvent>();
        services.AddManagedEventClearProgress<MahjongEvent, MahjongClearSubscriber>();
    }
}
