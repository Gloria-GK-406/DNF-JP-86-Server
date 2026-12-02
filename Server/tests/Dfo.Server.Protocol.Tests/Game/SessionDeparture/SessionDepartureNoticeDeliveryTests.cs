using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Protocol.Tests.Outbox;

namespace Dfo.Server.Protocol.Tests.Game.SessionDeparture;

/// <summary>
/// RQ-005 / RQ-006 delivery (AC-005, AC-006): one XO-5 ordered group in segment order, the owner's segment first
/// and Required, every later segment BestEffort and skipped when the owner's delivery fails (DR-10).
/// </summary>
/// <remarks>
/// Runs as a job against the real outbox and sender (<see cref="XoDelivery"/>), the way
/// <see cref="SessionDepartureStageDeliveryTests"/> observes the production projections behind it.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionDepartureNoticeDeliveryTests
{
    private static readonly NetworkConnectionId Owner = new("Game:owner");
    private static readonly NetworkConnectionId Town = new("Game:town");
    private static readonly NetworkConnectionId Friend = new("Game:friend");
    private static readonly NetworkConnectionId Guild = new("Game:guild");

    [Fact]
    public async Task Notices_are_registered_by_segment_in_one_group_whatever_order_they_were_handed_over_in()
    {
        await using var outbound = Outbound();

        await outbound.RunAsync(async () => await Delivery(outbound).DeliverAsync(
            [new GuildNotice(Guild), new TownNotice(Town, "a"), new OwnerNotice(Owner), new FriendNotice(Friend), new TownNotice(Town, "b")],
            CancellationToken.None));

        var entries = outbound.Recorder.Entries;
        Assert.Equal([Owner, Town, Town, Friend, Guild], entries.Select(entry => entry.Connection.ConnectionId));
        Assert.Equal(["OwnerNotice", "TownNotice:a", "TownNotice:b", "FriendNotice", "GuildNotice"],
            entries.Select(entry => Assert.IsType<XoProjected>(Assert.Single(entry.Messages)).Notification));
        Assert.Equal([1, 2, 3, 4, 5], entries.Select(entry => entry.Order!.Value.Sequence));
        Assert.All(entries, entry => Assert.Same(entries[0].Order!.Value.Group, entry.Order!.Value.Group));
        Assert.Equal(
            [OutboundDelivery.Required, OutboundDelivery.BestEffort, OutboundDelivery.BestEffort, OutboundDelivery.BestEffort, OutboundDelivery.BestEffort],
            entries.Select(entry => entry.Delivery));
    }

    [Fact]
    public async Task A_projection_is_given_every_notice_of_its_type_at_once_in_order()
    {
        await using var outbound = Outbound();
        var town = new TownProjection(outbound.Network);

        await outbound.RunAsync(async () => await Delivery(outbound, town).DeliverAsync(
            [new TownNotice(Town, "a"), new OwnerNotice(Owner), new TownNotice(Town, "b")], CancellationToken.None));

        Assert.Equal([["a", "b"]], town.Calls);
    }

    [Fact]
    public async Task Without_owner_notices_the_whole_group_is_best_effort()
    {
        await using var outbound = Outbound();

        await outbound.RunAsync(async () => await Delivery(outbound).DeliverAsync(
            [new FriendNotice(Friend), new TownNotice(Town, "a")], CancellationToken.None));

        Assert.All(outbound.Recorder.Entries, entry => Assert.Equal(OutboundDelivery.BestEffort, entry.Delivery));
        Assert.Equal([Town, Friend], outbound.Recorder.Entries.Select(entry => entry.Connection.ConnectionId));
    }

    [Fact]
    public async Task An_owner_whose_delivery_fails_skips_every_later_segment()
    {
        await using var outbound = Outbound();
        outbound.Transport.Fail(Owner);

        await outbound.RunAsync(async () => await Delivery(outbound).DeliverAsync(
            [new OwnerNotice(Owner), new TownNotice(Town, "a"), new FriendNotice(Friend), new GuildNotice(Guild)],
            CancellationToken.None));
        await outbound.SettledAsync();

        Assert.Equal([OutboundOutcome.Failed], outbound.Outcomes(Owner));
        Assert.Equal([OutboundOutcome.Skipped], outbound.Outcomes(Town));
        Assert.Equal([OutboundOutcome.Skipped], outbound.Outcomes(Friend));
        Assert.Equal([OutboundOutcome.Skipped], outbound.Outcomes(Guild));
    }

    [Fact]
    public async Task A_notice_nobody_projects_is_refused_before_anything_is_registered()
    {
        await using var outbound = Outbound();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => outbound.RunAsync(async () =>
            await Delivery(outbound).DeliverAsync([new OwnerNotice(Owner), new Unprojected()], CancellationToken.None)));

        Assert.Contains(nameof(Unprojected), error.Message, StringComparison.Ordinal);
        Assert.Empty(outbound.Recorder.Entries);
    }

    [Fact]
    public async Task Nothing_to_deliver_registers_nothing()
    {
        await using var outbound = Outbound();

        await outbound.RunAsync(async () => await Delivery(outbound).DeliverAsync([], CancellationToken.None));

        Assert.Empty(outbound.Recorder.Entries);
    }

    [Fact]
    public async Task A_second_projection_of_one_notice_or_a_segment_outside_the_table_is_refused()
    {
        await using var outbound = Outbound();

        var twice = Assert.Throws<InvalidOperationException>(() => new SessionDepartureNoticeDelivery(
            [new TownProjection(outbound.Network), new TownProjection(outbound.Network)], outbound.Ordering));
        Assert.Contains(nameof(TownNotice), twice.Message, StringComparison.Ordinal);

        var stray = Assert.Throws<InvalidOperationException>(() => new SessionDepartureNoticeDelivery(
            [new StrayProjection(outbound.Network)], outbound.Ordering));
        Assert.Contains(nameof(SessionDepartureNoticeSegments.Ordered), stray.Message, StringComparison.Ordinal);
    }

    private static XoDelivery Outbound()
    {
        var outbound = new XoDelivery();
        outbound.Connect(Owner);
        outbound.Connect(Town);
        outbound.Connect(Friend);
        outbound.Connect(Guild);
        return outbound;
    }

    /// <summary>The four projections, registered in an order unlike the segments', with any replaced.</summary>
    private static SessionDepartureNoticeDelivery Delivery(XoDelivery outbound, TownProjection? town = null) =>
        new([
            new Projection<GuildNotice>(SessionDepartureNoticeSegments.Guild, outbound.Network),
            new Projection<FriendNotice>(SessionDepartureNoticeSegments.Friend, outbound.Network),
            town ?? new TownProjection(outbound.Network),
            new Projection<OwnerNotice>(SessionDepartureNoticeSegments.OwnerRequired, outbound.Network),
        ], outbound.Ordering);

    private interface ITargeted : ISessionDepartureNotice
    {
        NetworkConnectionId Target { get; }

        string Frame { get; }
    }

    private sealed record OwnerNotice(NetworkConnectionId Target) : ITargeted
    {
        public string Frame => nameof(OwnerNotice);
    }

    private sealed record TownNotice(NetworkConnectionId Target, string Who) : ITargeted
    {
        public string Frame => nameof(TownNotice) + ":" + Who;
    }

    private sealed record FriendNotice(NetworkConnectionId Target) : ITargeted
    {
        public string Frame => nameof(FriendNotice);
    }

    private sealed record GuildNotice(NetworkConnectionId Target) : ITargeted
    {
        public string Frame => nameof(GuildNotice);
    }

    private sealed record Unprojected : ISessionDepartureNotice;

    /// <summary>Registers one frame per notice to its target, the way a projection registers in the running job.</summary>
    private class Projection<TNotice>(SessionDepartureNoticeSegment segment, INetworkMessageSender sender)
        : SessionDepartureNoticeProjection<TNotice>
        where TNotice : ITargeted
    {
        public override SessionDepartureNoticeSegment Segment => segment;

        protected override async ValueTask ProjectAsync(IReadOnlyList<TNotice> notices, CancellationToken cancellationToken)
        {
            foreach (var notice in notices)
                await sender.SendAsync(notice.Target, new XoProjected(notice.Frame), cancellationToken);
        }
    }

    private sealed class TownProjection(INetworkMessageSender sender)
        : Projection<TownNotice>(SessionDepartureNoticeSegments.TownPeers, sender)
    {
        public List<string[]> Calls { get; } = [];

        protected override ValueTask ProjectAsync(IReadOnlyList<TownNotice> notices, CancellationToken cancellationToken)
        {
            Calls.Add([.. notices.Select(notice => notice.Who)]);
            return base.ProjectAsync(notices, cancellationToken);
        }
    }

    private sealed class StrayProjection(INetworkMessageSender sender)
        : Projection<GuildNotice>(new SessionDepartureNoticeSegment("Stray"), sender);
}
