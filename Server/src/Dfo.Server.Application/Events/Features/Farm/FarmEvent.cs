using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class FarmEvent(FarmRuleService rules, FarmTownNpcRuleService town)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    internal const int TownId = 23;
    internal const int ShopNpcId = 3036;

    public static ManagedEventDefinition Definition { get; } = new(9508, "sheep-farm",
        new(0, "initial", false, "小羊牧场", "牧场", "从赛丽亚房间进入牧场，培养小羊并累计积分。", "", "", null, null),
        SupportsNewSeason: true)
    {
        ControlledContent = new() { Towns = [TownId] },
        Deployment = new("SheepFarm") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new()],
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadGuideAsync(townId, areaId, ct).ConfigureAwait(false) is { } shepherd ? [shepherd] : [];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => ValueTask.FromResult(new ManagedEventAvailability(
            rules.ReadFeedSeconds() is null ? "PVF 缺少有效的牧场计时时长（event/farmevent.evt）。" : null));
}

internal static class FarmRegistration
{
    internal static IServiceCollection AddFarm(this IServiceCollection services)
    {
        services.AddManagedEvent<FarmEvent>();
        services.TryAddSingleton<FarmRuleService>();
        services.TryAddSingleton<FarmTownNpcRuleService>();
        services.TryAddSingleton<IFarmDomainService, FarmDomainService>();
        services.AddNpcShopParticipant<IFarmDomainService>([FarmEvent.ShopNpcId], [],
            (farm, visit, ct) => farm.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonClearRewardContribution, FarmClearReward>());
        services.AddTownAccess<FarmTownAccess>(FarmTownAccess.Rules);
        return services;
    }
}

internal sealed class FarmTownNpcRuleService(IEntryPlacementRuleService entry, ITownDefinitionSource towns)
{
    internal async ValueTask<TownNpcPlacement?> ReadGuideAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!await entry.IsSeriaRoomAsync(townId, areaId, ct).ConfigureAwait(false)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;
        const int guideId = 3038;
        var path = area.MapPath.Replace('\\', '/');
        var filename = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(filename, "(r)"), path.Insert(filename, "(f)") })
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(guideId))
                return null;
        return new(townId, areaId, new(745, 255) { NpcId = guideId }, FacesLeft: true);
    }
}
