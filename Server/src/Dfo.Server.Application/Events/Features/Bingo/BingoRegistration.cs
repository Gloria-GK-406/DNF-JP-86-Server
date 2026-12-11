using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class BingoRegistration
{
    internal static IServiceCollection AddBingo(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new BingoNativeSettings(configuration.GetValue("Bingo:EnableNativeBoard", false)));
        services.AddSingleton<BingoNativeRuleService>();
        services.AddSingleton<BingoNativeDomainService>();
        services.AddSingleton<IBingoNativeDomainService>(sp => sp.GetRequiredService<BingoNativeDomainService>());
        services.AddStackableUseParticipant<BingoBoxUse>();
        services.AddManagedEvent<BingoEvent>();
        services.AddManagedEventClearProgress<BingoEvent, BingoClearSubscriber>();
        services.AddSingleton<BingoRuleService>();
        services.AddSingleton<IWorldDropContribution, BingoWorldDrop>();
        services.AddSingleton<BingoTownNpcRuleService>();
        services.AddSingleton<IBingoDomainService, BingoDomainService>();
        services.AddNpcShopParticipant<IBingoDomainService>([BingoTownNpcRuleService.NpcId], [],
            (bingo, visit, ct) => bingo.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        return services;
    }
}
