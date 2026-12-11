using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleEvent(JewelryBattleRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(JewelryBattleView.EventId, "jewelry-battle",
        new(0, "initial", false, "宝石争夺战", "宝石争夺战", "在赛丽亚房间向卡西提交悬赏令参加。", "", "", null, null),
        SupportsNewSeason: true)
    {
        TownNpcs = [new(JewelryBattleRuleService.Entrance)],
        Deployment = new("JewelryBattle") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.CanPlaceEntranceAsync(ct);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { HasDetail = false }];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(ct);
}

internal sealed record JewelryBattleOptions(bool DailyTicketMail, bool RewardsEnabled, int FragmentDropPercent);

internal static class JewelryBattleRegistration
{
    internal static void AddJewelryBattle(this IServiceCollection services, IConfiguration configuration)
    {
        var fragmentDropPercent = configuration.GetValue("JewelryBattle:FragmentDropPercent", 15);
        ArgumentOutOfRangeException.ThrowIfNegative(fragmentDropPercent, "JewelryBattle:FragmentDropPercent");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fragmentDropPercent, 100, "JewelryBattle:FragmentDropPercent");
        services.AddSingleton(new JewelryBattleOptions(configuration.GetValue("JewelryBattle:DailyTicketMail", true),
            configuration.GetValue("JewelryBattle:RewardsEnabled", true), fragmentDropPercent));
        services.AddManagedEvent<JewelryBattleEvent>();
        services.AddSingleton<JewelryBattleRuleService>();
        services.AddSingleton<IJewelryBattleDomainService, JewelryBattleDomainService>();
        services.AddNpcShopParticipant<IJewelryBattleDomainService>([JewelryBattleRuleService.NpcId], [],
            (jewelry, visit, ct) => jewelry.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<IWorldDropContribution, JewelryBattleWorldDrop>();
        services.AddOnlineTicketRefill<IJewelryBattleDomainService, JewelryBattleRuleService>(
            "jewelry-battle.ticket-refill.selection", 4, "RefillJewelryBattleTicketOnSelection", refillOnDailyReset: false);
    }
}
