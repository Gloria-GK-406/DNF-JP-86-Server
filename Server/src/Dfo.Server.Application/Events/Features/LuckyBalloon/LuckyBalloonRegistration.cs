using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class LuckyBalloonRegistration
{
    internal static IServiceCollection AddLuckyBalloon(this IServiceCollection services)
    {
        services.AddManagedEvent<LuckyBalloonEvent>();
        services.AddSingleton<LuckyBalloonRuleService>();
        services.AddSingleton<ILuckyBalloonDomainService, LuckyBalloonDomainService>();
        services.AddSingleton<IWorldDropContribution, LuckyBalloonWorldDrop>();
        services.AddStackableUseParticipant<LuckyBalloonBoxUse>();
        services.AddNpcShopParticipant<ILuckyBalloonDomainService>([LuckyBalloonEvent.ShopNpcId], [],
            (balloon, visit, ct) => balloon.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEventClearProgress<LuckyBalloonEvent, LuckyBalloonClearSubscriber>();
        return services;
    }
}
