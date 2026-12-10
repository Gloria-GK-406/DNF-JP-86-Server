using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal sealed record ManagedEventCarriedItemsChanged(SelectedSessionIdentity Session, DateTimeOffset At, IReadOnlyList<int> ItemIds)
    : INotification<ManagedEventCarriedItemsChanged>;

internal sealed class EventsChangedHandler(ISelectedSessionDomainService sessions, IEventPlayerProjectionDomainService projection,
    ManagedEventClientProjection clientFrames) : INotificationHandler<EventsChanged>, INotificationHandler<TownAreaEntered>,
    INotificationHandler<ManagedEventCarriedItemsChanged>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient, EventsChanged notice,
        CancellationToken cancellationToken)
    {
        if (!sessions.TryGetInWorld(recipient.CharacterId, out var session) || session.ConnectionId != recipient.ConnectionId
            || recipient.ExpectedSession is { } expected && expected != session)
            return [];

        var (at, state) = await projection.ReadNowAsync(session.AccountId, cancellationToken).ConfigureAwait(false);
        var frames = await clientFrames.ComposeAsync(new ManagedEventClientContext.Refresh(session, at, notice.Reason), cancellationToken)
            .ConfigureAwait(false);
        return sessions.IsInWorld(session)
            ? [.. ManagedEventClientProjection.EventBlock(state, frames.At(ManagedEventClientAnchor.RefreshAfterInformation),
                    frames.At(ManagedEventClientAnchor.RefreshAfterSchedules)), .. frames.At(ManagedEventClientAnchor.RefreshTail)]
            : [];
    }

    async ValueTask<IReadOnlyList<IServerNetworkMessage>> INotificationHandler<TownAreaEntered>.ComposeAsync(
        NotificationRecipient recipient, TownAreaEntered arrival,
        CancellationToken cancellationToken)
    {
        if (recipient.ExpectedSession is not { } session || session.ConnectionId != recipient.ConnectionId
            || !sessions.IsInWorld(session))
            return [];

        var frames = await clientFrames.ComposeAsync(new ManagedEventClientContext.TownAreaArrival(session,
            arrival.At, arrival.TownId, arrival.AreaId), cancellationToken).ConfigureAwait(false);
        return sessions.IsInWorld(session) ? frames.At(ManagedEventClientAnchor.AfterTownAreaArrival) : [];
    }

    async ValueTask<IReadOnlyList<IServerNetworkMessage>> INotificationHandler<ManagedEventCarriedItemsChanged>.ComposeAsync(
        NotificationRecipient recipient, ManagedEventCarriedItemsChanged change, CancellationToken ct)
    {
        if (recipient.ExpectedSession != change.Session || recipient.ConnectionId != change.Session.ConnectionId
            || !sessions.IsInWorld(change.Session))
            return [];

        var frames = await clientFrames.ComposeAsync(new ManagedEventClientContext.CarriedItemsChanged(change.Session,
            change.At, change.ItemIds), ct).ConfigureAwait(false);
        return sessions.IsInWorld(change.Session) ? frames.At(ManagedEventClientAnchor.AfterCarriedItemsChanged) : [];
    }
}
