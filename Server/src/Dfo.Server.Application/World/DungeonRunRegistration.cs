using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Sessions.Lifecycle;

namespace Dfo.Server.Application.World;

internal static class DungeonRunRegistration
{
    /// <summary>Registers the run store and each run service behind its own narrow interface.</summary>
    internal static IServiceCollection AddDungeonRuns(this IServiceCollection services)
    {
        services.TryAddSingleton<DungeonRunStore>();
        services.TryAddSingleton<DungeonSecretShopRuleService>();
        services.TryAddSingleton<IEpicPieceShopRunDomainService, DungeonRunStore.EpicPieceShopService>();
        services.TryAddSingleton<ILuckyDungeonEntryBenefits, LuckyDungeonEntryBenefits>();
        services.TryAddSingleton<DungeonFatigueCosts>();
        services.TryAddSingleton<DungeonFatigueRuleService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameplayBenefitSource<DungeonFatigueContext>, DungeonFatigueBurningBenefits>());
        services.TryAddSingleton<IDungeonRunQueryDomainService>(sp => sp.GetRequiredService<DungeonRunStore>());
        services.TryAddSingleton<DungeonRunStore.EntryService>();
        services.TryAddSingleton<IDungeonRunEntryDomainService>(sp => sp.GetRequiredService<DungeonRunStore.EntryService>());
        services.TryAddSingleton<IHerasTrapDomainService>(sp => sp.GetRequiredService<DungeonRunStore.EntryService>());
        services.TryAddSingleton<IDungeonRunCombatDomainService, DungeonRunStore.CombatService>();
        services.TryAddSingleton<IDungeonRunParticipantDomainService, DungeonRunStore.ParticipantService>();
        services.TryAddSingleton<IDungeonRunGroundDropDomainService, DungeonRunStore.GroundDropService>();
        services.TryAddSingleton<IDungeonRunSettlementDomainService, DungeonRunStore.SettlementService>();
        services.TryAddSingleton<IDungeonRunCardDomainService, DungeonRunStore.CardService>();
        services.TryAddSingleton<DungeonRunStore.TimerService>();
        services.TryAddSingleton<IDungeonRunTimerDomainService>(sp => sp.GetRequiredService<DungeonRunStore.TimerService>());
        services.TryAddSingleton<IMoroLaboratoryDefenseDomainService, MoroLaboratoryDefenseDomainService>();
        services.TryAddSingleton<IDungeonRunDepartureDomainService, DungeonRunStore.DepartureService>();
        services.TryAddSingleton<DungeonRunStore.YundyRunService>();
        services.TryAddSingleton<DungeonRunStore.AdventurerVacationService>();
        services.AddSessionDepartureParticipant<DungeonRunDepartureParticipant>();
        services.TryAddSingleton<DungeonRunStore.SkillPaymentService>();
        return services;
    }
}
