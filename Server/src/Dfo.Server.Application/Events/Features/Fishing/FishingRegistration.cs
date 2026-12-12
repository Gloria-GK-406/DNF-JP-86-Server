using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class FishingRegistration
{
    internal static IServiceCollection AddFishing(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Fishing");
        services.TryAddSingleton(new FishingRuleOptions(section.GetValue("MinimumLevel", 17), section.GetValue("WaitSeconds", 3)));
        services.TryAddSingleton<FishingTownNpcRuleService>();
        services.TryAddSingleton<FishingRuleService>();
        services.AddManagedEvent<FishingEvent>();
        services.TryAddSingleton<IFishingDomainService, FishingDomainService>();
        services.AddNpcShopParticipant<IFishingDomainService>([FishingTownNpcRuleService.MerchantNpcId], [FishingTownNpcRuleService.MerchantShopId],
            (fishing, visit, ct) => fishing.CanAccessShopAsync(visit.Session, visit.NpcId, visit.ShopId, visit.At, ct));
        services.AddScoped<FishingOnlineTask>();
        services.AddScheduledTask(new(FishingOnlineTask.TaskId,
            new IntervalTaskSchedule(FishingRuleService.OnlineSampleInterval), typeof(FishingOnlineTask)));
        return services;
    }
}
