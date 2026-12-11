using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class RecommendedClearRegistration
{
    internal const string MailSubscriberId = "event.recommended-clear-mail";

    internal static IServiceCollection AddRecommendedClear(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RecommendedClear");
        services.AddSingleton(new RecommendedClearRules(
            section.GetValue<int?>("MinimumLevel") ?? 17,
            section.GetSection("ExcludedDungeonIds").Get<int[]>() ?? [100],
            section.GetSection("Tiers").Get<RecommendedClearTier[]>() ??
                [new(1, 2660671, 3), new(3, 2660671, 5), new(6, 2660671, 10)]));
        services.AddSingleton<RecommendedClearRuleService>();
        services.AddSingleton<IRecommendedClearDomainService, RecommendedClearDomainService>();
        services.AddManagedEvent<RecommendedClearEvent>();
        services.AddManagedEventClearProgress<RecommendedClearEvent, RecommendedClearSubscriber>();
        services.AddDomainEvent<RecommendedClearTierEarned>("event.recommended-clear-tier-earned", 1);
        services.AddDomainSubscriber<RecommendedClearTierEarned, RecommendedClearMailSubscriber>(
            MailSubscriberId, DomainEventDeliveryPolicy.Reliable);
        return services;
    }
}
