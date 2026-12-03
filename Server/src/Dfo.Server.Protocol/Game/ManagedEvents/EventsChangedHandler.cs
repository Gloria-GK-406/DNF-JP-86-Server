using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal sealed class EventsChangedHandler(ISelectedSessionDomainService sessions, IEventPlayerProjectionDomainService projection,
    ManagedEventClientProjection clientFrames) : INotificationHandler<EventsChanged>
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
}
