using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events.Features.HotTime;

internal static class HotTimeRegistration
{
    internal static IServiceCollection AddHotTime(this IServiceCollection services)
    {
        services.AddManagedEvent<HotTimeEvent>();
        services.TryAddSingleton<HotTimeRuleService>();
        services.TryAddSingleton<HotTimeProgressService>();
        services.TryAddSingleton<IHotTimePlayerDomainService, HotTimePlayerDomainService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFatigueSpendParticipant, HotTimeFatigue>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameplayBenefitSource<DungeonExperienceBenefitContext>, HotTimeExperienceBenefits>());
        return services;
    }
}
