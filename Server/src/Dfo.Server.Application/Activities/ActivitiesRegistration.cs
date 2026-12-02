using Dfo.Server.Abstractions.Activities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Activities;

/// <summary>What the activity domain registers; called once from <see cref="ApplicationModule"/>.</summary>
internal static class ActivitiesRegistration
{
    internal static IServiceCollection AddActivities(this IServiceCollection services)
    {
        services.TryAddSingleton<CharacterActivityStore>();
        services.TryAddSingleton<CharacterActivityReading>();
        // Each reader under its own type, for a judgement that may take only some of them (RQ-008), and in the set the
        // full query and admission read whole.
        services.AddReader<DungeonParticipationActivityReader>();
        services.AddReader<IllusionTowerSeatActivityReader>();
        services.AddReader<BossTowerSeatActivityReader>();
        services.AddReader<OrdinaryRunActivityReader>();
        services.AddReader<DuelSeatActivityReader>();
        services.AddReader<TradeActivityReader>();
        services.AddReader<StreetAssaultInvitationActivityReader>();
        services.AddReader<StreetAssaultBattleActivityReader>();
        services.AddReader<PrivateStallActivityReader>();
        services.AddReader<ExpertStoreActivityReader>();
        services.AddReader<RaidRecruitmentActivityReader>();
        services.TryAddSingleton<ICharacterActivityQuery, CharacterActivityQuery>();
        services.TryAddSingleton<ICharacterActivityAdmission, CharacterActivityAdmission>();
        // The party commands' admission reads the seat, raid and run owners, which depend on the party service; no
        // owner may take it.
        services.TryAddSingleton<IPartyAdmissionDomainService, PartyAdmissionDomainService>();
        return services;
    }

    private static void AddReader<TReader>(this IServiceCollection services) where TReader : class, ICharacterActivityReader
    {
        services.TryAddSingleton<TReader>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICharacterActivityReader, TReader>(
            provider => provider.GetRequiredService<TReader>()));
    }
}
