using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>The leaver's own required notices, registered on its connection in one batch per connection.</summary>
/// <remarks>
/// The connection is the one the departure is happening on; nothing resolves it, because the session it belonged to
/// is gone by now. One batch keeps the notices together as the one required registration the segment opens with.
/// </remarks>
internal sealed class SessionDepartureOwnerNoticeProjection(IGameCommandOutbox outbox)
    : SessionDepartureNoticeProjection<SessionDepartureOwnerNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.OwnerRequired;

    protected override async ValueTask ProjectAsync(IReadOnlyList<SessionDepartureOwnerNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var connection in notices.GroupBy(notice => notice.Connection))
            await outbox.RegisterExplicitAsync(connection.Key,
                new GameExplicitMessageDelivery([.. connection.Select(notice => CleanupNoticeMessages.ToMessage(notice.Notice))], [])
                    { DirectIsConnectionLevel = true }, cancellationToken)
                .ConfigureAwait(false);
    }
}

/// <summary>A closed store's visitors outside the owner's town peers have their store window closed.</summary>
internal sealed class ExpertStoreVisitorDepartureProjection(ICommandProjections projections)
    : SessionDepartureNoticeProjection<ExpertStoreVisitorDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.ExpertStoreVisitors;

    protected override async ValueTask ProjectAsync(IReadOnlyList<ExpertStoreVisitorDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(notice.Audience),
                new SessionCleanupAnnounced([notice.Notice]), cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>The leaver's town peers hear everything that went with it in one announcement per audience.</summary>
/// <remarks>
/// A store that closed in the area comes before the departure itself, which is the order the client has always been
/// told them in; the notices are ordered by kind rather than by the participant that handed them over.
/// </remarks>
internal sealed class TownPeerDepartureProjection(ICommandProjections projections, PublicUpgradeProjection publicUpgrade)
    : SessionDepartureNoticeProjection<TownPeerDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.TownPeers;

    protected override async ValueTask ProjectAsync(IReadOnlyList<TownPeerDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        await publicUpgrade.CloseDepartedAsync(cancellationToken).ConfigureAwait(false);
        var audiences = new List<(IReadOnlyList<SelectedSessionIdentity> Audience, List<SelectedSessionCleanupNotice> Notices)>();
        foreach (var notice in notices)
        {
            var index = audiences.FindIndex(group => group.Audience.SequenceEqual(notice.Audience));
            if (index < 0) audiences.Add((notice.Audience, [notice.Notice]));
            else audiences[index].Notices.Add(notice.Notice);
        }

        foreach (var (audience, told) in audiences)
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(audience),
                new SessionCleanupAnnounced([.. told.OrderBy(Order)]), cancellationToken).ConfigureAwait(false);
    }

    private static int Order(SelectedSessionCleanupNotice notice) => notice.Kind switch
    {
        SelectedSessionCleanupNoticeKind.ExpertStoreClosed => 0,
        SelectedSessionCleanupNoticeKind.TownDeparture => 1,
        _ => throw new InvalidDataException($"Unknown selected-session cleanup notice '{notice.Kind}'."),
    };
}
