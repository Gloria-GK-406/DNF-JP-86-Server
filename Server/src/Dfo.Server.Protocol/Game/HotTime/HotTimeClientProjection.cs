using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Application.Events.Features.HotTime;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Events.Features.HotTime;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.HotTime;

internal sealed class HotTimeClientProjection(IHotTimePlayerDomainService hotTime)
    : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
                when change.EventId == HotTimeEvent.Definition.EventId => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientContext.TownReturn { OwnState: true } =>
                ManagedEventClientAnchor.AfterTownReturn,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null) return [];
        var state = await hotTime.ReadBuffAsync(context.Session, context.At, ct,
            returningToTown: context.Moment == ManagedEventClientMoment.TownReturn)
            .ConfigureAwait(false);
        var frames = Frames(state);
        return frames.Count == 0 ? [] : [new(anchor.Value, frames)];
    }

    internal static IReadOnlyList<CharacterBuffStateMessage> Frames(HotTimeBuffState state)
    {
        if (!state.Reconcile) return [];
        var buff = state.ActiveBuffId;
        // Reconcile only the reserved hot-time IDs. Existing client records update by ID.
        var frames = HotTimeAttributes.Stages.Where(stage => stage.BuffId != buff)
            .Select(stage => (CharacterBuffStateMessage)new CharacterBuffRemoved(stage.BuffId)).ToList();
        if (buff != 0) frames.Add(new CharacterBuffAdded(buff, State1: 1));
        return frames;
    }
}

internal static class HotTimeProtocolRegistration
{
    public static void AddHotTimeSlice(this IServiceCollection services) =>
        services.AddManagedEventClientParticipant<HotTimeClientProjection>(
            new(ManagedEventClientAnchor.RefreshTail, 509), new(ManagedEventClientAnchor.AfterTownReturn, 509));
}
