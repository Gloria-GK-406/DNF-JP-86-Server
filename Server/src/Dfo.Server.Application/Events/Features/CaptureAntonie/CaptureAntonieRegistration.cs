using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class CaptureAntonieRegistration
{
    internal static IServiceCollection AddCaptureAntonie(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(CaptureAntonieOptions.Read(configuration));
        services.AddManagedEvent<CaptureAntonieEvent>();
        services.TryAddSingleton<CaptureAntonieRuleService>();
        services.TryAddSingleton<CaptureAntonieDomainService>();
        services.AddSingleton<ICaptureObjectMissionSource>(sp => sp.GetRequiredService<CaptureAntonieDomainService>());
        services.AddNpcShopParticipant<CaptureAntonieDomainService>([CaptureAntonieRuleService.EggJarNpcId], [],
            (capture, visit, ct) => capture.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        return services;
    }
}
