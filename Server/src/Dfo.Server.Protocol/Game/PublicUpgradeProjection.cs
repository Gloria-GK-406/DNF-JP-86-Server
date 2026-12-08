using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.PublicUpgrade;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game;

public sealed class PublicUpgradeProjection(IPublicUpgradeRoomDomainService rooms, ITownAreaDomainService towns,
    IGameCommandOutbox outbox, TimeProvider clock)
{
    internal async ValueTask SweepAsync(IReadOnlyList<PublicUpgradeDeparture> departures,
        IReadOnlyList<PublicUpgradeRoom> expired, CancellationToken ct)
    {
        foreach (var departure in departures)
            await DepartureAsync(departure, ct).ConfigureAwait(false);
        foreach (var room in expired)
            await CancelAsync(room, ct).ConfigureAwait(false);
    }

    internal async ValueTask DepartureAsync(PublicUpgradeDeparture departure, CancellationToken ct,
        IReadOnlyList<SelectedSessionIdentity>? townAudience = null)
    {
        var room = departure.Room;
        if (room.Host.Session == departure.Actor)
        {
            var peers = townAudience ?? (towns.Find(room.Host.Area)?.Members ?? [])
                .Where(member => member.SharesTownPresence).Select(member => member.Session);
            var audience = departure.Spectators.Union(peers);
            var closed = PublicUpgradePackets.Closed(room);
            // A21 checks the active viewing flag when it processes 0x020E. Self 0x020C clears that flag.
            foreach (var recipient in audience)
                await SendAsync(recipient, closed, ct).ConfigureAwait(false);
            foreach (var viewer in departure.Spectators)
                await SendAsync(viewer, PublicUpgradePackets.Member(ServerMessageType.GamePublicUpgradeLeft, viewer.WireUserId), ct)
                    .ConfigureAwait(false);
            return;
        }
        var left = PublicUpgradePackets.Member(ServerMessageType.GamePublicUpgradeLeft, departure.Actor.WireUserId);
        await SendAsync(departure.Actor, left, ct).ConfigureAwait(false);
        await MembersAsync(room, left, ct).ConfigureAwait(false);
    }

    internal ValueTask CancelAsync(PublicUpgradeRoom room, CancellationToken ct) =>
        MembersAsync(room, new PublicUpgradeNotice(ServerMessageType.GamePublicUpgradeCancelled, []), ct);

    public ValueTask ShowResultAsync(PublicUpgradeRoom room, PublicUpgradeResult result, CancellationToken ct) =>
        AreaAsync(room, PublicUpgradePackets.Completed(room, result), ct);

    internal async ValueTask DetailsAsync(PublicUpgradeRoom room, SelectedSessionIdentity actor, CancellationToken ct)
    {
        await SendAsync(actor, PublicUpgradePackets.Details(room), ct).ConfigureAwait(false);
        if (room.Selection is { } selected)
        {
            await SendAsync(actor, PublicUpgradePackets.Selected(room, selected), ct).ConfigureAwait(false);
            await SendAsync(actor, PublicUpgradePackets.Preview(selected, clock.GetUtcNow()), ct).ConfigureAwait(false);
        }
        await SendAsync(actor, PublicUpgradePackets.Totals(room), ct).ConfigureAwait(false);
        if (room.LastResult is { } result)
            await SendAsync(actor, PublicUpgradePackets.Completed(room, result), ct).ConfigureAwait(false);
    }

    internal async ValueTask AreaAsync(PublicUpgradeRoom room, IGameNotiMessage notice, CancellationToken ct)
    {
        if (towns.Find(room.Host.Area) is not { } area) return;
        foreach (var member in area.Members.Where(member => member.SharesTownPresence))
            await SendAsync(member.Session, notice, ct).ConfigureAwait(false);
    }

    internal async ValueTask MembersAsync(PublicUpgradeRoom room, IGameNotiMessage notice, CancellationToken ct,
        SelectedSessionIdentity? except = null)
    {
        foreach (var member in room.Spectators.Prepend(room.Host))
            if (member.Session != except && rooms.IsHere(member))
                await SendAsync(member.Session, notice, ct).ConfigureAwait(false);
    }

    private ValueTask SendAsync(SelectedSessionIdentity actor, IGameNotiMessage message, CancellationToken ct) =>
        outbox.RegisterSessionNotiAsync(actor, message, ct);
}

internal sealed class PublicUpgradeDepartureNoticeProjection(PublicUpgradeProjection projection)
    : SessionDepartureNoticeProjection<PublicUpgradeSessionDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.PublicUpgrade;

    protected override async ValueTask ProjectAsync(IReadOnlyList<PublicUpgradeSessionDepartureNotice> notices,
        CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await projection.DepartureAsync(notice.Departure, cancellationToken, notice.TownAudience).ConfigureAwait(false);
    }
}

internal sealed class PublicUpgradeSweepTask(IPublicUpgradeRoomDomainService rooms, PublicUpgradeProjection projection) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext context,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        await projection.SweepAsync(rooms.RemoveDeparted(), rooms.CancelExpired(), ct).ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}

internal sealed record PublicUpgradeArrival(SelectedSessionIdentity Session) : INotification<PublicUpgradeArrival>
{
    internal static async ValueTask PublishAsync(ICommandProjections projections, SelectedSessionIdentity session, CancellationToken ct) =>
        _ = await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), new PublicUpgradeArrival(session), ct)
            .ConfigureAwait(false);
}

internal sealed class PublicUpgradeArrivalHandler(ITownAreaDomainService towns, IPublicUpgradeRoomDomainService rooms)
    : INotificationHandler<PublicUpgradeArrival>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        PublicUpgradeArrival notification, CancellationToken ct)
    {
        if (recipient.ExpectedSession != notification.Session
            || towns.Find(recipient.CharacterId) is not { } member || member.Session != notification.Session
            || rooms.Visible(member) is not { Count: > 0 } visible)
            return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([]);
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([PublicUpgradePackets.Rooms(visible),
            .. visible.Where(room => room.LastResult is not null).Select(room => PublicUpgradePackets.Completed(room, room.LastResult!))]);
    }
}
