using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class LuckyPickRegistration
{
    internal static void AddLuckyPick(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(LuckyPickRuleService.ReadDefaults(configuration.GetSection("LuckyPick")));
        services.AddManagedEvent<LuckyPickEvent>();
        services.AddManagedEventClearProgress<LuckyPickEvent, LuckyPickClearSubscriber>();
        services.TryAddSingleton<LuckyPickRuleService>();
        services.TryAddSingleton<LuckyPickTownNpcRuleService>();
        services.TryAddSingleton<ILuckyPickDomainService, LuckyPickDomainService>();
    }
}
