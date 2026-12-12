using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class DiceBoardRegistration
{
    internal static IServiceCollection AddDiceBoard(this IServiceCollection services)
    {
        services.AddManagedEvent<DiceBoardEvent>();
        services.AddSingleton<DiceBoardRuleService>();
        services.AddSingleton<IDiceBoardDomainService, DiceBoardDomainService>();
        return services;
    }
}
