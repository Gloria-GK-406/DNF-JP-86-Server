using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Data.Channel;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.AntonRaid;

/// <summary>Tells the raid projections that the selected session arrived: in the raid town first, then at all.</summary>
/// <remarks>Only when the frames after the completion marker are sent; the town arrival only on a raid channel.</remarks>
internal sealed class AntonRaidArrivalEntryParticipant : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.AntonArrival;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var session = context.Session;
        if (context.Channel.Kind == ChannelEntryKind.Raid)
            await context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([session]),
                new AntonRaidTownArrived(session), cancellationToken).ConfigureAwait(false);
        await context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([session]),
            new AntonRaidSessionArrived(session), cancellationToken).ConfigureAwait(false);
    }
}
