using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal static class HotDealRegistration
{
    internal static void AddHotDeal(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(HotDealRuleService.ReadSettings(configuration));
        services.AddSingleton<HotDealRuleService>();
        services.AddSingleton<IHotDealDomainService, HotDealDomainService>();
        services.AddNpcShopParticipant<IHotDealDomainService>([HotDealRuleService.EntranceNpcId], [],
            (deals, visit, ct) => deals.CanAccessNpcShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEvent<HotDealEvent>();
    }
}

internal sealed class HotDealEvent(HotDealRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(10540, "hot-deal",
        new(0, "first", false, "限时特卖", "限时特卖", "在暗黑城广场开放特惠专员和限量兑换。", "", "", null, null),
        SupportsNewSeason: false)
    {
        TownNpcs = [new(HotDealRuleService.EntranceNpc)],
    };

    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.CanPlaceEntranceNpcAsync(ct);

    internal static string ActivationId(EventConfiguration configuration) =>
        configuration.State?.GetString() ?? Definition.InitialConfiguration.SeasonId;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(null, prepareState && !configuration.Enabled
            ? JsonSerializer.SerializeToElement(Guid.NewGuid().ToString("N")) : null));

    public EventInfo[] ProjectInfo(EventConfiguration configuration)
    {
        var info = Definition.DetailedInfo(configuration, "");
        return rules.NativePanelEnabled
            ? [info with { EventId = 2290, LinkKey = "hot deal event window/0/0" }]
            : [info];
    }
}
