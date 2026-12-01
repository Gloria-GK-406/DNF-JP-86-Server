using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.UnitedFriend;

/// <summary>The leaver's friends in the world see it go offline (NOTI 0x0112, channel 0).</summary>
internal sealed class FriendDepartureNoticeProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<FriendDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.Friend;

    protected override async ValueTask ProjectAsync(IReadOnlyList<FriendDepartureNotice> notices, CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters(notice.Observers),
                new FriendWentOffline(notice.Character, notice.Name), cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>The characters keeping the leaver as a recent partner see its presence change to departed.</summary>
internal sealed class RecentPartnerDepartureNoticeProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<RecentPartnerDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.RecentPartner;

    protected override async ValueTask ProjectAsync(IReadOnlyList<RecentPartnerDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters(notice.Observers),
                new RecentPartnerPresenceChanged(notice.Character, notice.Name), cancellationToken).ConfigureAwait(false);
    }
}
