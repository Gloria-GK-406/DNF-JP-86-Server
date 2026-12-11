using Dfo.Server.Abstractions.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class LuckyCharacterScheduleRegistration
{
    internal static IServiceCollection AddLuckyCharacterSchedule(this IServiceCollection services)
    {
        services.AddManagedEvent<LuckyCharacterEvent>();
        services.TryAddSingleton<ILuckyCharacterPeriodSource, LuckyCharacterSchedulePeriodSource>();
        return services;
    }
}
