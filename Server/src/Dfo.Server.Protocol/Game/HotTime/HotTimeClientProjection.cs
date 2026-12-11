using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Application.Events.Features.HotTime;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.Fatigue;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.HotTime;

internal sealed class HotTimeClientProjection(IHotTimePlayerDomainService hotTime, ICharacterFatigueDomainService fatigue)
    : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry entry when entry.Snapshot.Events?.Information
                .Any(info => info.EventId == HotTimeEvent.NativeBurningEventId) == true => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
                when change.EventId == HotTimeEvent.Definition.EventId => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientContext.TownReturn { OwnState: true } =>
                ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.FatigueProjected => ManagedEventClientAnchor.AfterFatigue,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null) return [];
        var frames = new List<IGameServerMessage>();
        if (context.Moment is ManagedEventClientMoment.Entry or ManagedEventClientMoment.Refresh)
        {
            var balance = await fatigue.BalanceAtAsync(context.Session.CharacterId, context.At, ct).ConfigureAwait(false);
            if (balance.NativeBurnProgress.HasValue) frames.Add(new FatigueNotification(balance));
        }
        if (context.Moment != ManagedEventClientMoment.Entry)
        {
            var state = await hotTime.ReadBuffAsync(context.Session, context.At, ct,
                returningToTown: context.Moment == ManagedEventClientMoment.TownReturn).ConfigureAwait(false);
            frames.AddRange(Frames(state));
        }
        return frames.Count == 0 ? [] : [new(anchor.Value, frames)];
    }

    private static IReadOnlyList<CharacterBuffStateMessage> Frames(HotTimeBuffState state)
    {
        if (state.ActiveBuffId == 0 && state.RemovedBuffIds.IsDefaultOrEmpty) return [];
        var frames = new List<CharacterBuffStateMessage>();
        if (!state.RemovedBuffIds.IsDefaultOrEmpty)
            foreach (var buff in state.RemovedBuffIds)
                frames.Add(new CharacterBuffRemoved(buff));
        if (state.ActiveBuffId != 0) frames.Add(new CharacterBuffAdded(state.ActiveBuffId, State1: 1));
        return frames;
    }
}

internal static class HotTimeProtocolRegistration
{
    public static void AddHotTimeSlice(this IServiceCollection services) =>
        services.AddManagedEventClientParticipant<HotTimeClientProjection>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 509), new(ManagedEventClientAnchor.RefreshTail, 509),
            new(ManagedEventClientAnchor.AfterTownReturn, 509), new(ManagedEventClientAnchor.AfterFatigue, 509));
}
