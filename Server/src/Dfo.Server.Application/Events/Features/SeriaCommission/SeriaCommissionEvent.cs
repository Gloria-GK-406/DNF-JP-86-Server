using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class SeriaCommissionEvent(SeriaCommissionRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(537, "seria-commission",
        new(0, "initial", false, "赛丽亚特殊委托", "赛丽亚委托", "", "", "", null, null)
        {
            Parameters = SeriaCommissionRuleService.ConfigureParameters(null),
        }, SupportsNewSeason: true);

    public JsonElement ConfigureParameters(JsonElement? submitted) => SeriaCommissionRuleService.ConfigureParameters(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(configuration, ct);
}

internal static class SeriaCommissionRegistration
{
    internal static IServiceCollection AddSeriaCommission(this IServiceCollection services)
    {
        services.AddManagedEvent<SeriaCommissionEvent>();
        services.AddManagedEventClearProgress<SeriaCommissionEvent, SeriaCommissionClearSubscriber>();
        services.TryAddSingleton<SeriaCommissionRuleService>();
        services.TryAddSingleton<ISeriaCommissionDomainService, SeriaCommissionDomainService>();
        return services;
    }
}
