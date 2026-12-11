using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal static class HotDealRegistration
{
    internal static IServiceCollection AddHotDeal(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(HotDealRuleService.ReadSettings(configuration));
        services.AddSingleton<HotDealRuleService>();
        services.AddSingleton<IHotDealDomainService, HotDealDomainService>();
        services.AddNpcShopParticipant<IHotDealDomainService>([HotDealRuleService.EntranceNpcId], [],
            (deals, visit, ct) => deals.CanAccessNpcShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEvent<HotDealEvent>();
        return services;
    }
}

internal sealed class HotDealEvent(HotDealRuleService rules)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    // The client opens its own hot deal window from this identity.
    private const int NativePanelEventId = 2290;

    public static ManagedEventDefinition Definition { get; } = new(10540, "hot-deal",
        new(0, "first", false, "限时特卖", "限时特卖", "在暗黑城广场开放特惠专员和限量兑换。", "", "", null, null),
        SupportsNewSeason: false)
    {
        TownNpcs = [new(HotDealRuleService.EntranceNpc)],
        Calendar = [new(), new() { ClientEventId = NativePanelEventId, LinkKey = "hot deal event window/0/0" }],
    };

    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.CanPlaceEntranceNpcAsync(ct);

    internal static string ActivationId(EventConfiguration configuration) =>
        configuration.State?.GetString() ?? Definition.InitialConfiguration.SeasonId;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(null, prepareState && !configuration.Enabled
            ? JsonSerializer.SerializeToElement(Guid.NewGuid().ToString("N")) : null));

    // The native panel replaces the managed row with the client's own window identity.
    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        [rules.NativePanelEnabled ? declared[1] : declared[0]];
}
