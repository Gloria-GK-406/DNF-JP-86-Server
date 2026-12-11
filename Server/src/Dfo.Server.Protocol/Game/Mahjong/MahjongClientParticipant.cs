using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.Mahjong;

internal sealed class MahjongClientParticipant(IMahjongDomainService mahjong) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (context is ManagedEventClientContext.Refresh
            && context is not ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: MahjongDefinition.EventId } })
            return [];

        var availability = await mahjong.AvailabilityAsync(context.Session, context.At, ct).ConfigureAwait(false);
        if (availability is null)
            return context.Moment == ManagedEventClientMoment.Refresh ? [new([new MahjongCountMessage(0)])] : [];

        var attempts = availability.Attempts;
        List<GameStateSynchronizationMessage> frames = [];
        if (availability.PromptWindow && attempts > 0
            && (context.Moment == ManagedEventClientMoment.Entry || context.Moment == ManagedEventClientMoment.TownReturn && attempts == 1))
            frames.Add(new MahjongCountMessage(1, Prompt: true));
        if (frames.Count == 0 || attempts != 1)
            frames.Add(new MahjongCountMessage(attempts));
        return [new(frames)];
    }
}
