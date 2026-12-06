using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.HugePumpkin;

internal sealed class HugePumpkinDailyBuffProjection(IHugePumpkinDomainService pumpkin) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        ManagedEventClientAnchor? anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterSchedules,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: HugePumpkinDailyBuff.EventId }
                or EventRefreshReason.EventSignal { EventId: HugePumpkinDailyBuff.EventId, Kind: HugePumpkinDailyBuff.ResetSignal } }
                => ManagedEventClientAnchor.RefreshTail,
            _ => null,
        };
        if (anchor is not { } placement) return [];
        var buff = await pumpkin.DailyBuffAsync(context.Session.CharacterId, context.At, ct);
        if (context.Moment == ManagedEventClientMoment.Entry)
            return buff is { } entry ? [new(placement, [new CharacterBuffAdded(entry, State1: 1)])] : [];

        var frames = new List<IGameServerMessage>(HugePumpkinDailyBuff.Tiers.Count);
        foreach (var id in HugePumpkinDailyBuff.Tiers)
            if (id != buff) frames.Add(new CharacterBuffRemoved(id));
        if (buff is { } active) frames.Add(new CharacterBuffAdded(active, State1: 1));
        return [new(placement, frames)];
    }
}
