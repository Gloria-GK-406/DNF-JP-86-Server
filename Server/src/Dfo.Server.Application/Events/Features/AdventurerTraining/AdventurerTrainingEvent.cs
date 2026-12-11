using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingEvent(AdventurerTrainingRuleService rules, AdventurerTrainingTownNpcRuleService town)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    internal const int NativeEventId = 284;
    internal const byte ActivityTown = IAdventurerTrainingDomainService.ActivityTown;
    // Local calendar entry. Native event 284 has a separate client flow.
    public static ManagedEventDefinition Definition { get; } = new(IAdventurerTrainingDomainService.EventId, "adventurer-training",
        new(0, "initial", false, "冒险家养成", "冒险家养成", "从赛丽亚房间的「我的幸福小家」进入。",
            "", "", null, null), SupportsNewSeason: true)
    {
        ControlledContent = new() { Towns = [ActivityTown] },
        TownNpcsAwaitConfiguration = true,
        Calendar = [new() { ClientEventId = NativeEventId }],
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } house ? [house] : [];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(ct);
}

internal sealed class AdventurerTrainingTownNpcRuleService(AdventurerTrainingRuleService rules, IEntryPlacementRuleService rooms)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct) =>
        rules.IsEntrySourceTown(townId) && await rooms.IsSeriaRoomAsync(townId, areaId, ct).ConfigureAwait(false)
            ? new TownNpcPlacement(townId, areaId, new(600, 300) { NpcId = 3093 }, FacesLeft: true)
            : null;
}

internal static class AdventurerTrainingRegistration
{
    internal static IServiceCollection AddAdventurerTraining(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("AdventurerTraining");
        services.TryAddSingleton(provider => new AdventurerTrainingRuleService(section,
            provider.GetRequiredService<Dfo.Server.Abstractions.Content.IDungeonDefinitionSource>(),
            provider.GetRequiredService<Dfo.Server.Abstractions.Inventory.IItemPlacementRuleService>()));
        services.AddManagedEvent<AdventurerTrainingEvent>();
        services.AddManagedEventClearProgress<AdventurerTrainingEvent, AdventurerTrainingClearSubscriber>();
        services.TryAddSingleton<AdventurerTrainingTownNpcRuleService>();
        services.TryAddSingleton<IAdventurerTrainingDomainService, AdventurerTrainingDomainService>();
        services.AddTownAccess<AdventurerTrainingTownAccess>(AdventurerTrainingTownAccess.Rules);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonEntryRoute, AdventurerTrainingVacationRoute>());
        services.AddNpcShopParticipant<IAdventurerTrainingDomainService>([IAdventurerTrainingDomainService.ShopNpc], [],
            (training, visit, ct) => training.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<INpcShopPriceContribution, AdventurerTrainingCoinPrice>();
        services.AddSingleton<IWorldDropContribution, AdventurerTrainingWorldDrop>();
        services.AddScoped<AdventurerTrainingOnlineTask>();
        services.AddScheduledTask(new(AdventurerTrainingOnlineTask.TaskId,
            new IntervalTaskSchedule(TimeSpan.FromSeconds(30)), typeof(AdventurerTrainingOnlineTask)));
        return services;
    }
}
