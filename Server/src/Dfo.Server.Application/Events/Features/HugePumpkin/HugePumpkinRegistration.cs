using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class HugePumpkinRegistration
{
    internal static IServiceCollection AddHugePumpkin(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(HugePumpkinRuleService.ReadDefaults(configuration));
        services.AddManagedEvent<HugePumpkinEvent>();
        services.TryAddSingleton<HugePumpkinRuleService>();
        services.TryAddSingleton<IHugePumpkinDomainService, HugePumpkinDomainService>();
        services.AddNpcShopParticipant<IHugePumpkinDomainService>([HugePumpkinRuleService.FarmerNpcId], [],
            (pumpkin, visit, ct) => pumpkin.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonClearRewardContribution, HugePumpkinClearReward>());
        services.AddScoped<HugePumpkinDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new("huge-pumpkin.daily-refresh",
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(HugePumpkinDailyRefresh)));
        return services;
    }
}

internal sealed class HugePumpkinDailyRefresh(ISelectedSessionSnapshotQuery sessions, IEventManagementDomainService managed,
    ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext context, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var online = sessions.Snapshot();
        if (online.Count > 0 && await managed.IsOpenAsync<HugePumpkinEvent>(clock.GetUtcNow(), ct))
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(online),
                new EventsChanged(new EventRefreshReason.EventSignal(HugePumpkinDailyBuff.EventId, EventRefreshReason.EventSignal.DayResetKind)), ct);
        return ScheduledTaskBusinessResult.Success;
    }
}
