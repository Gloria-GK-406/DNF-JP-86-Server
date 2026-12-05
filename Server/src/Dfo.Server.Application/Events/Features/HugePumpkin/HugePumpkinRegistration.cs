using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class HugePumpkinRegistration
{
    internal static IServiceCollection AddHugePumpkin(this IServiceCollection services, IConfiguration configuration)
    {
        int Setting(string key, int fallback) => configuration[$"HugePumpkin:{key}"] is not { } raw
            ? fallback : int.TryParse(raw, out var value) ? value : 0;

        services.TryAddSingleton(new HugePumpkinEvent.Rules(Setting("MaximumHp", 4), Setting("StageCandy", 1)));
        services.AddManagedEvent<HugePumpkinEvent>();
        services.TryAddSingleton<HugePumpkinTownNpcRuleService>();
        services.TryAddSingleton<IHugePumpkinDomainService, HugePumpkinDomainService>();
        return services;
    }
}
