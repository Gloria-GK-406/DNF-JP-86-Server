using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GuessNumberRegistration
{
    internal static IServiceCollection AddGuessNumber(this IServiceCollection services)
    {
        services.AddSingleton<GuessNumberRuleService>();
        services.AddManagedEvent<GuessNumberEvent>();
        services.AddSingleton<IGuessNumberDomainService, GuessNumberDomainService>();
        services.AddNpcShopParticipant<IGuessNumberDomainService>([GuessNumberEvent.GuideNpcId], [],
            (guess, visit, ct) => guess.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<IWorldDropContribution, GuessNumberWorldDrop>();
        return services;
    }
}
