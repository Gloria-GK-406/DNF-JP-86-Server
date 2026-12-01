using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// The projections of the notices that share a frame: town peers hear everything that went with the leaver in one
/// announcement, the store first; the owner's notices are one required batch on its connection.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SessionDepartureNoticeProjectionTests
{
    [Fact]
    public async Task Town_peer_notices_for_one_audience_are_one_announcement_with_the_store_first()
    {
        var (world, around) = await SessionDepartureDifferentialTests.WorldAsync();
        await using var _ = world;
        var leaver = around.Leaver.WireUserId;
        var departed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.TownDeparture, leaver);
        var closed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, leaver);

        await DeliverAsync(world,
            new TownPeerDepartureNotice([around.Peer], departed),
            new TownPeerDepartureNotice([around.Visitor], departed),
            new TownPeerDepartureNotice([around.Peer], closed));

        Assert.Equal(
            [([around.Peer], [closed, departed]), ([around.Visitor], [departed])],
            world.Projections.Published.Select(entry => (
                ((NotificationAudience.TheseSessions)entry.Audience).Sessions.ToArray(),
                ((SessionCleanupAnnounced)entry.Notification).Notices.ToArray())).ToArray());
    }

    [Fact]
    public async Task The_owners_notices_are_one_required_batch_on_its_connection_ahead_of_everything_else()
    {
        var (world, around) = await SessionDepartureDifferentialTests.WorldAsync();
        await using var _ = world;
        var leaver = around.Leaver;
        var closed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, leaver.WireUserId);
        var departed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.TownDeparture, leaver.WireUserId);

        await DeliverAsync(world,
            new TownPeerDepartureNotice([around.Peer], departed),
            new SessionDepartureOwnerNotice(leaver.ConnectionId, closed),
            new SessionDepartureOwnerNotice(leaver.ConnectionId, departed));

        var entries = world.Xo.Recorder.Entries;
        Assert.Equal(2, entries.Count);
        Assert.Equal(leaver.ConnectionId, entries[0].Connection.ConnectionId);
        Assert.Equal([nameof(ExpertStoreClosedMessage), nameof(TownDepartureMessage)],
            entries[0].Messages.Select(message => message.GetType().Name));
        Assert.Equal([OutboundDelivery.Required, OutboundDelivery.BestEffort], entries.Select(entry => entry.Delivery));
        Assert.Equal([1, 2], entries.Select(entry => entry.Order!.Value.Sequence));
    }

    private static async Task DeliverAsync(SessionDepartureHarness world, params ISessionDepartureNotice[] notices)
    {
        var delivery = world.ComposeDelivery();
        await world.RunAsync(async () => await delivery.DeliverAsync(notices, CancellationToken.None));
        await world.Xo.SettledAsync();
    }
}
