using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.Trade;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Kind = Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// A trade, a street assault invitation and a street assault battle are written to the activity store by their owner,
/// and every way each ends (its owner closing it on request, the sweep that closes what is no longer usable, the
/// departure of one side) lets go of the side left behind through that same owner.
/// </summary>
public sealed partial class OccupancyDepartureTests
{
    // ---- trade ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_trade_holds_both_sides_from_the_invitation_and_an_ended_trade_until_it_is_closed()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        await world.RunAsync(() =>
        {
            var trade = trades.Invite(peer, leaver, 0)!;
            AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.TradeUnaccepted, peer, leaver);

            Assert.True(trades.Accept(trade));
            AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.TradeAccepted, peer, leaver);

            // Ended by a side's move, the trade is still found until something closes it, and so is the activity.
            trades.Invalidate(leaver);
            Assert.False(trades.IsUsable(trade));
            Assert.Same(trade, trades.Find(peer));
            AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.TradeAccepted, peer, leaver);

            Assert.True(trades.Close(trade));
            AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.None, peer, leaver);
        });
    }

    [Fact]
    public async Task A_trade_the_expiry_task_closes_lets_go_of_both_sides()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        await world.RunAsync(async () =>
        {
            // Unaccepted: an accepted trade's closure also refreshes inventories, which this world does not hold.
            trades.Invalidate(trades.Invite(peer, leaver, 0)!.Invitee);
            AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.TradeUnaccepted, peer, leaver);

            var expiry = ProtocolAlgorithmFixture.Create<TradeExpiryTask>(trades, world.Sessions, world.Xo.Game);
            await expiry.RunAsync(null!, null!, CancellationToken.None);
        });
        await world.Xo.SettledAsync();

        Assert.Null(trades.Find(peer));
        AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.None, peer, leaver);
    }

    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_trade_closed_by_a_departure_lets_go_of_the_side_left_behind(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        await world.RunAsync(() => Assert.NotNull(trades.Invite(leaver, peer, 0)));
        AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.TradeUnaccepted, peer);

        await LeaveAsync(world, leaver, entry);

        Assert.Null(trades.Find(peer));
        AssertHeld(world, Kind.TradeUnaccepted | Kind.TradeAccepted, Kind.None, peer, leaver);
    }

    /// <summary>A side's move ends the trade, but until it is closed the side is still trading and an invitation is refused.</summary>
    [Fact]
    public async Task An_ended_trade_not_yet_closed_still_refuses_a_street_assault_invitation()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        SelectedSessionIdentity third = null!;
        await world.RunAsync(() => third = world.Enter(12, "Game:third", world.Area));
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        var invitations = Invitations(world, TimeProvider.System, trades);
        world.Occupancies.StreetAssaultInvitations = invitations;
        IPlayerTradeSession trade = null!;
        await world.RunAsync(async () =>
        {
            trade = trades.Invite(peer, leaver, 0)!;
            trades.Invalidate(leaver);
            Assert.False(trades.IsUsable(trade));
            await using var transaction = world.Scope.Begin();
            Assert.False(await invitations.InviteAsync(third, peer, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        });

        await world.RunAsync(async () =>
        {
            Assert.True(trades.Close(trade));
            await using var transaction = world.Scope.Begin();
            Assert.True(await invitations.InviteAsync(third, peer, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, third, peer);
    }

    // ---- street assault invitation -------------------------------------------------------------------------------

    [Fact]
    public async Task A_street_assault_invitation_holds_both_sides_from_its_commit_until_its_close_commits()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var invitations = Invitations(world, TimeProvider.System);
        world.Occupancies.StreetAssaultInvitations = invitations;

        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.True(await invitations.InviteAsync(peer, leaver, CancellationToken.None));
            // Not found before it commits, by the owner or the store.
            Assert.Null(invitations.Find(peer));
            AssertHeld(world, Kind.StreetAssaultInvitation, Kind.None, peer, leaver);
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, peer, leaver);

        var invitation = invitations.Find(peer)!;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            invitations.Close(invitation);
            AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, peer, leaver);
            await transaction.CommitAsync(CancellationToken.None);
        });

        Assert.Null(invitations.Find(peer));
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.None, peer, leaver);
    }

    [Fact]
    public async Task A_street_assault_invitation_the_expiry_task_closes_lets_go_of_both_sides()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var clock = new ManualClock();
        var invitations = Invitations(world, clock);
        world.Occupancies.StreetAssaultInvitations = invitations;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.True(await invitations.InviteAsync(peer, leaver, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, peer, leaver);

        // Past its lifetime it is still found, and still held, until the sweep removes it.
        clock.Now += new StreetAssaultRuleService().InvitationLifetime + TimeSpan.FromSeconds(1);
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, peer, leaver);
        await world.RunAsync(async () =>
        {
            var expiry = ProtocolAlgorithmFixture.Create<StreetAssaultInvitationExpiryTask>(invitations, world.Projections);
            await expiry.RunAsync(null!, null!, CancellationToken.None);
        });
        await world.Xo.SettledAsync();

        Assert.Null(invitations.Find(peer));
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.None, peer, leaver);
    }

    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_street_assault_invitation_withdrawn_by_a_departure_lets_go_of_the_side_left_behind(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var invitations = Invitations(world, TimeProvider.System);
        world.Occupancies.StreetAssaultInvitations = invitations;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.True(await invitations.InviteAsync(leaver, peer, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.StreetAssaultInvitation, peer);

        await LeaveAsync(world, leaver, entry);

        Assert.Null(invitations.Find(peer));
        AssertHeld(world, Kind.StreetAssaultInvitation, Kind.None, peer, leaver);
    }

    // ---- street assault battle -----------------------------------------------------------------------------------

    [Fact]
    public async Task A_street_assault_battle_holds_both_fighters_from_its_commit_until_leaving_it_commits()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var battles = Battles(world, TimeProvider.System);
        world.Occupancies.StreetAssaultBattles = battles;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.NotNull(battles.Open(new StreetAssaultInvitation(leaver, peer)));
            Assert.Null(battles.Find(peer));
            AssertHeld(world, Kind.StreetAssaultBattle, Kind.None, peer, leaver);
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.StreetAssaultBattle, peer, leaver);

        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.NotNull(battles.Leave(peer));
            AssertHeld(world, Kind.StreetAssaultBattle, Kind.StreetAssaultBattle, peer, leaver);
            await transaction.CommitAsync(CancellationToken.None);
        });

        Assert.Null(battles.Find(peer));
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.None, peer, leaver);
    }

    [Fact]
    public async Task A_street_assault_battle_the_expiry_ends_lets_go_of_both_fighters()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var clock = new ManualClock();
        var battles = Battles(world, clock);
        world.Occupancies.StreetAssaultBattles = battles;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.NotNull(battles.Open(new StreetAssaultInvitation(leaver, peer)));
            await transaction.CommitAsync(CancellationToken.None);
        });

        // Nobody loaded in time: still found, and still held, until the sweep ends it.
        clock.Now += new StreetAssaultRuleService().LoadLimit + TimeSpan.FromSeconds(1);
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.StreetAssaultBattle, peer, leaver);
        await world.RunAsync(async () =>
        {
            // What the expiry task does with each battle it finds due, each in its own write.
            foreach (var battle in battles.Due())
            {
                await using var transaction = world.Scope.Begin();
                Assert.NotNull(battles.Expire(battle));
                await transaction.CommitAsync(CancellationToken.None);
            }
        });

        Assert.Null(battles.Find(peer));
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.None, peer, leaver);
    }

    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_street_assault_battle_ended_by_a_departure_lets_go_of_the_fighter_left_behind(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var battles = Battles(world, TimeProvider.System);
        world.Occupancies.StreetAssaultBattles = battles;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.NotNull(battles.Open(new StreetAssaultInvitation(leaver, peer)));
            await transaction.CommitAsync(CancellationToken.None);
        });
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.StreetAssaultBattle, peer);

        await LeaveAsync(world, leaver, entry);

        Assert.Null(battles.Find(peer));
        AssertHeld(world, Kind.StreetAssaultBattle, Kind.None, peer, leaver);
    }

    // ---- the store -----------------------------------------------------------------------------------------------

    /// <summary>Each of <paramref name="holders"/> holds exactly <paramref name="expected"/> of <paramref name="kinds"/> in the store.</summary>
    private static void AssertHeld(SessionDepartureHarness world, CharacterActivity kinds, CharacterActivity expected,
        params SelectedSessionIdentity[] holders)
    {
        foreach (var holder in holders) Assert.Equal(expected, world.Activities.Read(holder, kinds));
    }

    private static StreetAssaultInvitationDomainService Invitations(SessionDepartureHarness world, TimeProvider clock,
        IPlayerTradeDomainService? trades = null) =>
        new(Probes, clock, new StreetAssaultRuleService(), world.Sessions, world.Locations, world.Parties,
            new CharacterActivityReading(world.Sessions, world.Activities),
            new DuelSeatActivityReader(TestRequired.Absent<IPvpRoomQueryDomainService>()),
            new TradeActivityReader(trades ?? TestRequired.Absent<IPlayerTradeDomainService>()),
            TestRequired.Absent<ICharacterRelationQueryDomainService>(), world.Scope, world.Activities);

    private static StreetAssaultBattleDomainService Battles(SessionDepartureHarness world, TimeProvider clock) =>
        new(Probes, clock, new StreetAssaultRuleService(), world.Sessions, world.Locations,
            ProtocolAlgorithmFixture.TownTransit(null, world.Sessions, world.Locations, world.Runtime), world.Scope,
            NullLogger<StreetAssaultBattleDomainService>.Instance, world.Activities);

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
