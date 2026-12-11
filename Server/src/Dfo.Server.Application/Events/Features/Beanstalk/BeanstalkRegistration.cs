using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class BeanstalkRegistration
{
    internal static IServiceCollection AddBeanstalk(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<BeanstalkEvent>();
        services.AddManagedEventClearProgress<BeanstalkEvent, BeanstalkClearSubscriber>();
        services.TryAddSingleton(new BeanstalkRewardPolicy(
            Math.Clamp(configuration.GetValue("Beanstalk:LeavesPerClear", 4), 1, 100),
            Math.Clamp(configuration.GetValue("Beanstalk:NormalEggs", 1), 1, 100),
            Math.Clamp(configuration.GetValue("Beanstalk:KronosEggs", 2), 1, 100)));
        services.TryAddSingleton<BeanstalkRuleService>();
        services.TryAddSingleton<BeanstalkDomainService>();
        services.TryAddSingleton<IBeanstalkDomainService>(
            sp => sp.GetRequiredService<BeanstalkDomainService>());
        services.AddNpcShopParticipant<IBeanstalkDomainService>([BeanstalkRuleService.NpcId], [],
            (beanstalk, visit, ct) => beanstalk.CanAccessShopAsync(visit.Session, visit.NpcId, ct));
        services.TryAddSingleton<BeanstalkDungeonDomainService>();
        services.AddSingleton<IDungeonEntryRoute>(sp => sp.GetRequiredService<BeanstalkDungeonDomainService>());
        services.AddSingleton<IDungeonBossClearHook>(sp => sp.GetRequiredService<BeanstalkDungeonDomainService>());
        return services;
    }
}
