using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.OneToOneChat;

/// <summary>Each member left behind in a conversation the departure ended has its window closed, on its exact session.</summary>
internal sealed class ConversationDepartureNoticeProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<ConversationDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.Conversation;

    protected override async ValueTask ProjectAsync(IReadOnlyList<ConversationDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var departure in notices.SelectMany(notice => notice.Departures))
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([departure.Remaining.Session]),
                new ChatConversationLeft(departure), cancellationToken).ConfigureAwait(false);
    }
}
