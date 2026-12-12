using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.World.BossTower;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class DailyBossTowerRegistration
{
    internal static IServiceCollection AddDailyBossTower(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<DailyBossTowerEvent>();
        services.AddManagedEventClearProgress<DailyBossTowerEvent, DailyBossTowerClearSubscriber>();
        var fragments = DailyBossTowerRuleService.ReadClearFragments(configuration);
        services.TryAddSingleton(sp => new DailyBossTowerRuleService(sp.GetRequiredService<IDungeonDefinitionSource>(),
            sp.GetRequiredService<IBossTowerRuleService>(), fragments));
        services.TryAddSingleton<DailyBossTowerDomainService>();
        services.TryAddSingleton<IDailyBossTowerDomainService>(sp => sp.GetRequiredService<DailyBossTowerDomainService>());
        services.AddSingleton<IBossTowerCompletionParticipant>(sp => sp.GetRequiredService<DailyBossTowerDomainService>());
        return services;
    }
}
