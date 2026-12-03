using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Sessions;

/// <summary>What the Sessions domain registers; called once from <see cref="Dfo.Server.Application.ApplicationModule"/>.</summary>
internal static class SessionsRegistration
{
    internal static IServiceCollection AddSessions(this IServiceCollection services)
    {
        services.TryAddSingleton<SelectedSessionDomainService>();
        services.TryAddSingleton<ISelectedSessionRefreshDomainService, SelectedSessionRefreshDomainService>();
        services.TryAddSingleton<ISelectedSessionDomainService>(sp => sp.GetRequiredService<SelectedSessionDomainService>());
        services.TryAddSingleton<ISelectedSessionSnapshotQuery>(sp => sp.GetRequiredService<SelectedSessionDomainService>());
        services.TryAddSingleton<ISelectedSessionWorldEntryQuery>(sp => sp.GetRequiredService<SelectedSessionDomainService>());
        services.TryAddSingleton<IInWorldSessionSnapshotQuery>(sp => sp.GetRequiredService<SelectedSessionDomainService>());
        services.TryAddSingleton<ISelectedCharacterCurrentViewDomainService, SelectedCharacterCurrentViewDomainService>();
        services.TryAddSingleton<IExpertStoreDomainService, ExpertStoreDomainService>();
        services.TryAddSingleton<ExpertStorePlacementRuleService>();
        services.TryAddSingleton<IExpertStoreGameplayDomainService, ExpertStoreGameplayDomainService>();
        services.TryAddSingleton<IPvpLobbyDomainService, PvpLobbyDomainService>();
        services.AddSessionDepartureParticipant<ExpertStoreDepartureParticipant>();
        services.AddSessionDepartureParticipant<PvpLobbyDepartureParticipant>();
        services.TryAddSingleton<ISessionAdjacentEntryDomainService, SessionAdjacentEntryDomainService>();
        // Participants register themselves with their domain; the delivery is the protocol's.
        services.TryAddSingleton<SessionDepartureCoordinator>();
        services.TryAddSingleton<ICommandGhostCleanup, CommandGhostCleanup>();
        services.AddInternalCommandHandler<SweepGhostSessionsCommand, bool, SweepGhostSessionsCommandHandler>();
        services.AddTypedGameplayTimer<GhostSessionSweep>();
        services.TryAddSingleton<ISelectCharacterSessionEntryDomainService, SelectCharacterSessionEntryService>();
        return services;
    }
}
