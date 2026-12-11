using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class JewelryBattleRegistration
{
    internal static IServiceCollection AddJewelryBattle(this IServiceCollection services, IConfiguration configuration)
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
        return services;
    }
}
