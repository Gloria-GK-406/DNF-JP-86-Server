using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.PrivateStore;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Trade;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.PrivateStore;
using Dfo.Server.Protocol.Game.StreetAssault;
using Dfo.Server.Protocol.Game.Trade;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// RQ-008 / RQ-009(a)(b) (AC-008): a trade, a street assault invitation or battle, an aura party teleport and a stall
/// end with the session that held them, and whoever is left is told in the departure itself. Nothing here runs an
/// expiry task or moves a clock: what is observed is what the disconnect or the return to selection did.
/// </summary>
[Trait("Category", "Unit")]
public sealed partial class OccupancyDepartureTests
{
    public enum Entry { Disconnect, ReturnToSelection }

    // ---- trade ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_trade_closes_with_the_side_that_left_and_the_other_side_is_told_in_the_departure(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        IPlayerTradeSession trade = null!;
        await world.RunAsync(() => trade = Assert.IsAssignableFrom<IPlayerTradeSession>(trades.Invite(peer, leaver, 0)));

        await LeaveAsync(world, leaver, entry);

        Assert.Null(trades.Find(peer));
        Assert.False(trades.IsUsable(trade));
        // The unanswered invitation's closure: a refusal to the inviter that is still here.
        AssertToldAfterTownPeers(world, peer, nameof(TradePeerReply));
    }

    [Fact]
    public async Task An_accepted_trade_is_handed_over_closed_for_its_other_side()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        world.Occupancies.Trades = trades;
        var delivery = new RecordingNoticeDelivery();
        IPlayerTradeSession trade = null!;
        await world.RunAsync(async () =>
        {
            trade = trades.Invite(leaver, peer, 0)!;
            Assert.True(trades.Accept(trade));
            await SessionDepartureComposition.Coordinator(world.Domain(), delivery).DepartUngatedAsync(leaver, notifyOwner: false);
        });

        var notice = Assert.IsType<PlayerTradeDepartureNotice>(Assert.Single(delivery.Delivered.Single(),
            handed => handed is PlayerTradeDepartureNotice));
        Assert.Same(trade, notice.Trade);
        Assert.True(notice.Trade.Accepted);
        Assert.Null(trades.Find(peer));
    }

    /// <summary>
    /// A side that crosses into another area, or leaves town, ends the trade there and then: coming back to the same
    /// area on the same channel does not revive it, and the expiry task closes it with the closure the other side has
    /// always been sent.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_trade_ends_when_a_side_moves_and_stays_ended_when_it_comes_back(bool leavesTown)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var trades = Trades(world);
        var transit = ProtocolAlgorithmFixture.TownTransit(null, world.Sessions, world.Locations, world.Runtime, trades);
        IPlayerTradeSession trade = null!;
        await world.RunAsync(async () =>
        {
            trade = trades.Invite(peer, leaver, 0)!;
            Assert.True(trades.IsUsable(trade));

            if (leavesTown)
                Assert.Single(transit.LeaveTown([leaver], TownAreaDepartureReason.DungeonEntry));
            else
                Assert.Equal(TownAreaMembershipChangeKind.Transferred, transit.Cross(leaver, world.Elsewhere, 10, 20, true)?.Kind);
            Assert.False(trades.IsUsable(trade));

            // Back where the trade was opened, on the same channel, meeting the other side again.
            if (leavesTown)
                Assert.Single(await transit.ReturnToTownAsync(
                    [new TownReturnRequest(leaver, world.Area.ChannelId, new CharacterPositionState(world.Area.TownId, world.Area.AreaId, 120, 240, 0))],
                    CancellationToken.None));
            else
                Assert.Equal(TownAreaMembershipChangeKind.Transferred, transit.Cross(leaver, world.Area, 120, 240, true)?.Kind);
            Assert.Equal(world.Locations.Find(peer.CharacterId)!.Area, world.Locations.Find(leaver.CharacterId)!.Area);
            Assert.False(trades.IsUsable(trade));
            Assert.Same(trade, trades.Find(peer));

            var expiry = ProtocolAlgorithmFixture.Create<TradeExpiryTask>(trades, world.Sessions, world.Xo.Game);
            await expiry.RunAsync(null!, null!, CancellationToken.None);
        });
        await world.Xo.SettledAsync();

        Assert.Null(trades.Find(peer));
        Assert.Contains(SessionDepartureWorlds.Frames(world),
            frame => frame.Connection == peer.ConnectionId.Value && frame.Name == nameof(TradePeerReply));
    }

    // ---- street assault ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Entry.Disconnect, true)]
    [InlineData(Entry.ReturnToSelection, false)]
    public async Task A_street_assault_invitation_is_withdrawn_with_either_side_and_the_other_is_told(Entry entry, bool leaverInvites)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var invitations = new StreetAssaultInvitationDomainService(Probes, TimeProvider.System, new StreetAssaultRuleService(),
            world.Sessions, world.Locations, world.Parties, new CharacterActivityReading(world.Sessions, world.Activities),
            new DuelSeatActivityReader(TestRequired.Absent<IPvpRoomQueryDomainService>()),
            new TradeActivityReader(TestRequired.Absent<IPlayerTradeDomainService>()), TestRequired.Absent<ICharacterRelationQueryDomainService>(), world.Scope,
            world.Activities);
        world.Occupancies.StreetAssaultInvitations = invitations;
        var (inviter, invitee) = leaverInvites ? (leaver, peer) : (peer, leaver);
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.True(await invitations.InviteAsync(inviter, invitee, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        });
        Assert.Equal(new StreetAssaultInvitation(inviter, invitee), invitations.Find(peer));

        await LeaveAsync(world, leaver, entry);

        Assert.Null(invitations.Find(peer));
        Assert.Null(invitations.Find(leaver));
        AssertToldAfterTownPeers(world, peer, "StreetAssaultParticipantFrames");
        // The inviter's request window closes; the invitee's answer window is refused (as when the invitation expires).
        var told = world.Projections.Published.Where(published => published.Notification is StreetAssaultParticipantFrames
            && Sessions(published.Audience).Contains(peer)).Select(published => (StreetAssaultParticipantFrames)published.Notification).Single();
        Assert.Equal(leaverInvites ? typeof(Protocol.Game.Party.ResponsePeerRefusal) : typeof(Protocol.Game.Party.StreetAssaultInvitationClosedMessage),
            Assert.Single(told.Messages).GetType());
    }

    /// <summary>
    /// The fighter left behind goes back to the town it fought in and is told the battle ended; the leaver is not put
    /// back into any town area, which would announce a leaving session's arrival.
    /// </summary>
    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_street_assault_ends_with_the_fighter_who_left_and_only_the_other_goes_back_to_town(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var transit = ProtocolAlgorithmFixture.TownTransit(null, world.Sessions, world.Locations, world.Runtime);
        var battles = new StreetAssaultBattleDomainService(Probes, TimeProvider.System, new StreetAssaultRuleService(), world.Sessions,
            world.Locations, transit, world.Scope, NullLogger<StreetAssaultBattleDomainService>.Instance, world.Activities);
        world.Occupancies.StreetAssaultBattles = battles;
        await world.RunAsync(async () =>
        {
            await using var transaction = world.Scope.Begin();
            Assert.NotNull(battles.Open(new StreetAssaultInvitation(leaver, peer)));
            await transaction.CommitAsync(CancellationToken.None);
        });
        Assert.NotNull(battles.Find(peer));
        Assert.Null(world.Locations.Find(peer.CharacterId));
        Assert.Null(world.Locations.Find(leaver.CharacterId));

        await LeaveAsync(world, leaver, entry);

        Assert.Null(battles.Find(peer));
        Assert.Null(battles.Find(leaver));
        Assert.Equal(world.Area, world.Locations.Find(peer.CharacterId)?.Area);
        Assert.Null(world.Locations.Find(leaver.CharacterId));
        var told = world.Projections.Published.Select(published => (published.Audience, published.Notification as StreetAssaultParticipantFrames))
            .Where(published => published.Item2 is not null).ToArray();
        var (audience, frames) = Assert.Single(told);
        Assert.Equal([peer], Sessions(audience));
        Assert.Contains(frames!.Messages, message => message is StreetAssaultEnded);
        Assert.Contains(frames.Messages, message => message is StreetAssaultClosed);
    }

    [Fact]
    public async Task With_the_probes_off_no_street_assault_is_sampled()
    {
        var departures = new SessionDepartureCoordinatorTests.Departures();
        var invitations = TestRequired.Absent<IStreetAssaultInvitationDomainService>((method, _) =>
            method.Name == nameof(IStreetAssaultInvitationDomainService.Find) ? throw new InvalidOperationException("sampled") : null);
        var battles = TestRequired.Absent<IStreetAssaultBattleDomainService>((method, _) =>
            method.Name == nameof(IStreetAssaultBattleDomainService.Find) ? throw new InvalidOperationException("sampled") : null);

        await departures.RunAsync(departures.Coordinator(new StreetAssaultInvitationDepartureParticipant(invitations),
            new StreetAssaultBattleDepartureParticipant(battles)));

        Assert.Empty(departures.Delivered!);
    }

    // ---- aura party teleport -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Entry.Disconnect, false)]
    [InlineData(Entry.ReturnToSelection, true)]
    public async Task An_aura_teleport_waiting_on_the_leaver_is_cancelled_and_the_party_is_told(Entry entry, bool leaderLeaves)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        var aura = new AuraPartyTeleportDomainService(world.Parties, world.Locations, WornAura(), new AuraPartyTeleportRuleService(AuraCooldown()),
            TimeProvider.System);
        world.Occupancies.AuraTeleports = aura;
        var (leader, member) = leaderLeaves ? (leaver, peer) : (peer, leaver);
        AuraPartyTeleportInvitation invitation = null!;
        await world.RunAsync(async () =>
        {
            Assert.True(world.Parties.RequestInvite(Party(world, leader), Party(world, member), new PartyInviteDisplayState(0, 0, 0, 0)).Succeeded);
            Assert.True(world.Parties.AcceptInvite(Party(world, member), Party(world, leader)).Succeeded);
            var plan = new GuildPartyTeleportPlan(world.Elsewhere, new CharacterPositionState(world.Elsewhere.TownId, world.Elsewhere.AreaId, 1, 2, 0),
                [world.Locations.Find(leader.CharacterId)!, world.Locations.Find(member.CharacterId)!]);
            invitation = Assert.IsType<AuraPartyTeleportInvitation>(await aura.OpenAsync(Party(world, leader),
                new GuildPartyTeleportTarget(world.Elsewhere.TownId, world.Elsewhere.AreaId, 1, 2, 0), plan, CancellationToken.None));
        });
        Assert.Same(invitation, aura.Find(peer.CharacterId, world.Locations.Find(peer.CharacterId)!.VisitId));

        await LeaveAsync(world, leaver, entry);

        Assert.Null(aura.Find(peer.CharacterId, world.Locations.Find(peer.CharacterId)!.VisitId));
        AssertToldAfterTownPeers(world, peer, "AuraPartyTeleportStatus");
        var status = world.Projections.Published.Select(published => published.Notification)
            .OfType<Protocol.Game.GuildContents.AuraPartyTeleportStatus>().Single();
        Assert.Equal(Protocol.Game.GuildContents.AuraPartyTeleportStage.Cancelled, status.Stage);
        Assert.Same(invitation, status.Invitation);
    }

    // ---- stall ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// RQ-009(a): a seller leaving tells its visitors and its area what a seller closing the stall tells them; the
    /// goods are not touched, the return task mails them back (<see cref="PrivateStoreVisitTests"/>).
    /// </summary>
    [Theory]
    [InlineData(Entry.Disconnect)]
    [InlineData(Entry.ReturnToSelection)]
    public async Task A_stall_comes_down_with_its_seller_and_its_visitors_and_area_are_told(Entry entry)
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var (leaver, peer) = await PairAsync(world);
        SelectedSessionIdentity bystander = null!;
        await world.RunAsync(() => bystander = world.Enter(12, "Game:bystander", world.Area));
        var stores = Stalls(world);
        world.Occupancies.PrivateStores = stores;
        world.Occupancies.PrivateStoreQuery = stores;
        await world.RunAsync(async () =>
        {
            await stores.OpenAsync(leaver, new(0, world.Area.TownId, world.Area.AreaId, 100, 200), null, CancellationToken.None);
            stores.Enter(peer, leaver);
        });
        Assert.Equal(leaver, stores.Visiting(peer));

        await LeaveAsync(world, leaver, entry);

        Assert.Null(stores.Find(leaver.CharacterId));
        Assert.Null(stores.Visiting(peer));
        var told = world.Projections.Published.Where(published => published.Notification is PrivateStoreBroadcast).ToArray();
        Assert.Equal(2, told.Length);
        Assert.Equal([peer], Sessions(told[0].Audience));
        Assert.Equal(ServerMessageType.GamePrivateStoreForceClosed, ((PrivateStoreBroadcast)told[0].Notification).Message.MessageType);
        Assert.Equal(new HashSet<CharacterId> { peer.CharacterId, bystander.CharacterId }, Characters(told[1].Audience).ToHashSet());
        Assert.Equal(ServerMessageType.GamePrivateStoreClosed, ((PrivateStoreBroadcast)told[1].Notification).Message.MessageType);
        AssertToldAfterTownPeers(world, peer, nameof(PrivateStoreBroadcast));
    }

    // ---- the world -----------------------------------------------------------------------------------------------

    private static async Task<(SelectedSessionIdentity Leaver, SelectedSessionIdentity Peer)> PairAsync(SessionDepartureHarness world)
    {
        SelectedSessionIdentity leaver = null!, peer = null!;
        await world.RunAsync(() =>
        {
            leaver = world.Enter(new AccountId(1), new CharacterId(1), "Game:leaver", world.Area);
            peer = world.Enter(11, "Game:peer", world.Area);
        });
        return (leaver, peer);
    }

    private static async Task LeaveAsync(SessionDepartureHarness world, SelectedSessionIdentity leaver, Entry entry)
    {
        await (entry == Entry.Disconnect ? world.DisconnectAsync(leaver) : world.ReturnToSelectionAsync(leaver));
        await world.Xo.SettledAsync();
        Assert.False(world.Sessions.IsInWorld(leaver));
    }

    /// <summary>
    /// The peer was told in the departure's ordered group, best effort, after the town peers heard the leaver go: new
    /// notices are registered in the general segment, never ahead of the ones the client has always been sent first.
    /// </summary>
    private static void AssertToldAfterTownPeers(SessionDepartureHarness world, SelectedSessionIdentity peer, string frame)
    {
        var frames = SessionDepartureWorlds.Frames(world).Where(entry => entry.Connection == peer.ConnectionId.Value).ToArray();
        var departure = Assert.Single(frames, entry => entry.Name == nameof(Protocol.Game.StateSynchronization.SessionCleanupAnnounced));
        var told = frames.Last(entry => entry.Name == frame);
        Assert.NotNull(departure.Group);
        Assert.Equal(departure.Group, told.Group);
        Assert.True(told.Sequence > departure.Sequence);
        Assert.Equal(Abstractions.Execution.OutboundDelivery.BestEffort, told.Delivery);
    }

    private static IReadOnlyList<SelectedSessionIdentity> Sessions(NotificationAudience audience) =>
        Assert.IsType<NotificationAudience.TheseSessions>(audience).Sessions;

    private static IReadOnlyList<CharacterId> Characters(NotificationAudience audience) =>
        Assert.IsType<NotificationAudience.TheseCharacters>(audience).CharacterIds;

    private static PlayerTradeDomainService Trades(SessionDepartureHarness world) =>
        new(world.Sessions, world.Locations, world.Locations, TestRequired.Absent<ICharacterRelationQueryDomainService>(), null!, TimeProvider.System,
            world.Activities);

    private static readonly StreetAssaultProbes Probes = new(Invitations: true, Battles: true);

    private static PartyCharacterSnapshot Party(SessionDepartureHarness world, SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId,
            new PartyDirectoryScope(world.Area.ChannelId, world.Area.TownId, world.Area.AreaId));

    private const int AuraItem = 777;

    private static IAuraPartyTeleportContentSource AuraCooldown() => TestRequired.Absent<IAuraPartyTeleportContentSource>((method, args) =>
        method.Name == nameof(IAuraPartyTeleportContentSource.CooldownOf) && (int)args![0]! == AuraItem ? TimeSpan.FromMinutes(1) : null);

    /// <summary>Every leader wears the aura in the worn avatar slot the rule reads.</summary>
    private static ICharacterBusinessInventoryDomainService WornAura()
    {
        var worn = new ItemReference(new object(), new ContainerId("worn"), 9, 1, new ItemSnapshot
        {
            ItemId = AuraItem,
            ItemUid = new ItemIdentity(9001),
            AvatarDetail = new InventoryAvatarDetailState(0, 0, new byte[30], 0, 0, 0),
        });
        var container = TestRequired.Absent<IBusinessItemContainer>((method, _) =>
            method.Name == nameof(IBusinessItemContainer.GetAsync) ? ValueTask.FromResult<ItemReference?>(worn) : null);
        var store = TestRequired.Absent<IBusinessInventoryStore>((method, _) =>
            method.Name == nameof(IBusinessInventoryStore.FindContainer) ? container : null);
        return TestRequired.Absent<ICharacterBusinessInventoryDomainService>((method, _) =>
            method.Name == nameof(ICharacterBusinessInventoryDomainService.GetStore) ? store : null);
    }

    /// <summary>The stall service over this world's sessions and town areas; a seller holding the licence, nothing in custody.</summary>
    private static PrivateStoreDomainService Stalls(SessionDepartureHarness world)
    {
        IReadOnlyList<AccountPremiumEntryState> licence = [new((int)PremiumServiceType.PrivateStoreLicense, long.MaxValue)];
        var premium = TestRequired.Absent<IAccountPremiumServices>((method, _) =>
            method.Name == nameof(IAccountPremiumServices.ReadAsync) ? ValueTask.FromResult(licence) : null);
        var premiums = TestRequired.Absent<IPremiumServiceDomainService>((method, _) =>
            method.Name == nameof(IPremiumServiceDomainService.For) ? premium : null);
        return new PrivateStoreDomainService(new PrivateStoreRuleService(), null!, premiums, world.Sessions, world.Locations,
            null!, null!, null!, TestRequired.Absent<IItemDomainStore>(), null!, null!, null!, world.Scope, TimeProvider.System,
            new CharacterActivityReading(world.Sessions, world.Activities), new ExpertStoreActivityReader(world.Stores), world.Activities);
    }
}
