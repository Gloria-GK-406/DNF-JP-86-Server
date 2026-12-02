using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.PrivateStore;

/// <summary>What a stall coming down tells: its visitors (0x50) and everyone else in its town area (0x4F).</summary>
/// <remarks>The same two frames whether the seller closed the stall or its session left.</remarks>
internal static class PrivateStoreClosureNotices
{
    internal static async ValueTask PublishAsync(ICommandProjections projections, ITownAreaDomainService townAreas,
        PrivateStoreView store, IReadOnlyList<SelectedSessionIdentity> visitors, CancellationToken ct)
    {
        if (visitors.Count > 0)
            _ = await projections.ProjectAsync(new NotificationAudience.TheseSessions(visitors),
                new PrivateStoreBroadcast(new PrivateStoreNotice(ServerMessageType.GamePrivateStoreForceClosed, [])), ct).ConfigureAwait(false);
        await ToAreaAsync(projections, townAreas, store, new PrivateStoreNotice(ServerMessageType.GamePrivateStoreClosed,
            PrivateStorePayloadCodec.Closed(store.Owner.WireUserId)), ct).ConfigureAwait(false);
    }

    /// <summary>Tells everyone else standing in the stall's town area.</summary>
    internal static async ValueTask ToAreaAsync(ICommandProjections projections, ITownAreaDomainService townAreas,
        PrivateStoreView store, IGameServerMessage notice, CancellationToken ct)
    {
        var area = townAreas.Find(new TownAreaKey(store.Spot.ChannelId, store.Spot.TownId, store.Spot.AreaId));
        var others = area?.Members.Select(member => member.CharacterId).Where(id => id != store.Owner.CharacterId).ToArray() ?? [];
        if (others.Length > 0)
            _ = await projections.ProjectAsync(new NotificationAudience.TheseCharacters(others), new PrivateStoreBroadcast(notice), ct)
                .ConfigureAwait(false);
    }
}

/// <summary>A stall its seller's departure took down tells its visitors and its area as a stall its seller closed.</summary>
/// <remarks>
/// Delivered after the seller's session has ended: it no longer stands in the area, and a visitor that left in the
/// meantime is no longer reachable.
/// </remarks>
internal sealed class PrivateStoreDepartureNoticeProjection(ICommandProjections projections, ITownAreaDomainService townAreas)
    : SessionDepartureNoticeProjection<PrivateStoreDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.General;

    protected override async ValueTask ProjectAsync(IReadOnlyList<PrivateStoreDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await PrivateStoreClosureNotices.PublishAsync(projections, townAreas, notice.Store, notice.Visitors, cancellationToken)
                .ConfigureAwait(false);
    }
}
