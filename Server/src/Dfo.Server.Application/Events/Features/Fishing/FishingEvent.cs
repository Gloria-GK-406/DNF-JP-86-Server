using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class FishingEvent(FishingRuleService rules, FishingTownNpcRuleService pond, TimeProvider clock)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    // GM owns this local identity. The client-visible flag is the one declared in the pond NPC script.
    public static ManagedEventDefinition Definition { get; } = new(60095, "fishing",
        new(0, "initial", false, "钓鱼", "钓鱼", "在活动城镇的区域聊天输入 !fish 查看玩法。",
            "", "", null, null), SupportsNewSeason: true)
    {
        // The native mode needs the pond, so enabling it also places the pond NPCs unless configured otherwise.
        Deployment = new("Fishing")
        {
            SwitchedSurfaces = [ManagedEventSurface.TownNpc],
            Fallbacks = ImmutableDictionary<ManagedEventSurface, string>.Empty.Add(ManagedEventSurface.TownNpc, "EnableNative"),
        },
        Calendar = [new(), new() { ClientEventId = FishingTownNpcRuleService.VisibilityEventId }],
    };

    public ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        pond.ReadPlacementsAsync(townId, areaId, ct);

    // Native play shows only the native identity; the dynamic pond needs that identity open beside the managed row.
    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) => rules.Native
        ? [declared[1] with { Description = "从活动图标领取鱼饵，在暗黑城活动广场的池塘钓鱼。" }]
        : pond.Enabled
        ? [declared[0], declared[1] with { HasDetail = false, StartNotice = "", EndNotice = "" }]
        : [declared[0]];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        rules.CheckAvailabilityAsync(clock.GetUtcNow(), ct);
}

internal static class FishingRegistration
{
    internal static IServiceCollection AddFishing(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Fishing");
        services.TryAddSingleton(new FishingRuleOptions(section.GetValue("TownId", 2), section.GetValue("MinimumLevel", 17),
            section.GetValue("WaitSeconds", 3), section.GetValue("ReelSeconds", 30), section.GetValue("DailyBait", 5),
            section.GetValue("DailyAttempts", 20), section.GetValue("ExchangeCost", 3), section.GetValue("ExchangeBait", 1),
            section.GetValue("EnableNative", section.GetValue("EnableTownNpc", false))));
        services.TryAddSingleton<FishingTownNpcRuleService>();
        services.TryAddSingleton<FishingRuleService>();
        services.AddManagedEvent<FishingEvent>();
        services.TryAddSingleton<IFishingDomainService, FishingDomainService>();
        services.AddNpcShopParticipant<IFishingDomainService>([FishingTownNpcRuleService.MerchantNpcId], [FishingTownNpcRuleService.MerchantShopId],
            (fishing, visit, ct) => fishing.CanAccessShopAsync(visit.Session, visit.NpcId, visit.ShopId, visit.At, ct));
        services.AddScoped<FishingOnlineTask>();
        services.AddScheduledTask(new(FishingOnlineTask.TaskId,
            new IntervalTaskSchedule(FishingRuleService.OnlineSampleInterval), typeof(FishingOnlineTask)));
        return services;
    }
}
