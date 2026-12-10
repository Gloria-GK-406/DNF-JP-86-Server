using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EpicRoad;

internal sealed class EpicRoadClientParticipant(IEpicRoadAccessDomainService epicRoad) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken cancellationToken)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged
                { EventId: IEpicRoadDomainService.EventId } or EventRefreshReason.EventSignal
                { EventId: IEpicRoadDomainService.EventId } } => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null)
            return [];

        var remaining = await epicRoad.RemainingAsync(context.Session.AccountId, context.At, cancellationToken)
            .ConfigureAwait(false);
        if (remaining is null && context is not ManagedEventClientContext.Refresh)
            return [];
        return [new(anchor.Value, [new AccountDungeonRemainingEntries(IEpicRoadDomainService.DungeonId, remaining ?? 0)])];
    }
}

internal static class EpicRoadRegistration
{
    internal static void AddEpicRoadSlice(IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<EpicRoadClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 538),
            new(ManagedEventClientAnchor.RefreshTail, 538),
            new(ManagedEventClientAnchor.AfterTownReturn, 538),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 538));
    }
}
