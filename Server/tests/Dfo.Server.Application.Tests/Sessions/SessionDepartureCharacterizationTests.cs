using System.Text;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.AntonRaid;
using Dfo.Server.Protocol.Game.GuildPresence;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Tests.Outbox;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// What a selected session's departure does, driven through each production entry that ends one: the disconnect
/// observer, return to selection, and a selection that replaces the session on the same connection or another.
/// </summary>
/// <remarks>
/// <para>
/// These cases pin the behaviour the departure has today so that changing how it is composed cannot change it
/// unnoticed. Each case reads only the entry it drove, the domain state left behind and the frames the real outbox
/// registered; the departure mechanism itself is assembled in <see cref="SessionDepartureHarness.ComposeDeparture"/>.
/// </para>
/// <para>
/// The leaver holds everything a departure releases: a town area shared with a peer, an expert store with a visitor
/// from another area, a party, a raid recruitment, a conversation, friends, a recent partner, a guild, a duel room
/// seat and lobby readiness, a run in each tower, a stored container and a position to keep.
/// </para>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionDepartureCharacterizationTests
{
    /// <summary>The notification stages, in the order the departure announces them.</summary>
    private static readonly string[] Announced =
        ["store-visitors", "town-peers", "party", "raid", "conversation", "friends", "recent-partners", "guild"];

    /// <summary>
    /// The stages that register entries in the departure's ordered group: all of them, the ones addressed by character
    /// through the sessions those characters have in the world.
    /// </summary>
    private static readonly string[] Registered = Announced;

    /// <summary>How each registered stage is delivered. The party stage keeps its own required delivery inside the group.</summary>
    private static readonly Dictionary<string, OutboundDelivery> DeliveryOf = new()
    {
        ["owner"] = OutboundDelivery.Required,
        ["store-visitors"] = OutboundDelivery.BestEffort,
        ["town-peers"] = OutboundDelivery.BestEffort,
        ["party"] = OutboundDelivery.Required,
        ["raid"] = OutboundDelivery.BestEffort,
        ["conversation"] = OutboundDelivery.BestEffort,
        ["friends"] = OutboundDelivery.BestEffort,
        ["recent-partners"] = OutboundDelivery.BestEffort,
        ["guild"] = OutboundDelivery.BestEffort,
    };

    private static readonly CharacterId PreviousCharacter = new(500);

    // ---- disconnect -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_disconnect_releases_everything_the_session_held()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, new AccountId(1), new CharacterId(1));

        await world.DisconnectAsync(around.Leaver);
        await world.Xo.SettledAsync();

        AssertReleased(world, around);
        Assert.False(world.Users.TryGetByConnection(around.Leaver.ConnectionId, out _));
    }

    [Fact]
    public async Task A_disconnect_announces_the_departure_in_the_shared_order_without_an_owner_notice()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, new AccountId(1), new CharacterId(1));

        await world.DisconnectAsync(around.Leaver);
        await world.Xo.SettledAsync();

        Assert.Equal(world.Projections.Published.Count, AssertAnnounced(world, around).Count);
        var group = AssertRegistered(world, around, ownerNotice: false);
        Assert.Equal(world.Xo.Recorder.Entries, group);
        Assert.All(group, entry => Assert.Equal(OutboundOutcome.Delivered, world.Xo.Observer.OutcomeOf(entry)));
    }

    // ---- return to selection ------------------------------------------------------------------------------------

    [Fact]
    public async Task Returning_to_selection_releases_everything_the_session_held()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, new AccountId(1), new CharacterId(1));

        await world.ReturnToSelectionAsync(around.Leaver);
        await world.Xo.SettledAsync();

        AssertReleased(world, around);
        Assert.True(world.Users.TryGetByConnection(around.Leaver.ConnectionId, out _));
        Assert.False(world.Xo.CloseRegistered(around.Leaver.ConnectionId));
    }

    [Fact]
    public async Task Returning_to_selection_announces_the_departure_before_the_return_reply()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, new AccountId(1), new CharacterId(1));

        await world.ReturnToSelectionAsync(around.Leaver);
        await world.Xo.SettledAsync();

        Assert.Equal(world.Projections.Published.Count, AssertAnnounced(world, around).Count);
        var group = AssertRegistered(world, around, ownerNotice: false);
        var entries = world.Xo.Recorder.Entries;
        var reply = entries.ToList().FindIndex(entry => Named(entry) == "ReturnToSelectionResponse");
        Assert.True(reply > entries.ToList().IndexOf(group[^1]), "the return reply was registered inside the departure");
        Assert.Equal(["ReturnToSelectionResponse", "AccountCharacterRosterResponse", "HonorLevelInfoNotice"],
            entries.Skip(reply).Select(Named));
        Assert.All(entries.Skip(reply), entry => Assert.Null(entry.Order));
    }

    // ---- a selection on the same connection -----------------------------------------------------------------------

    [Fact]
    public async Task A_same_connection_switch_releases_everything_the_previous_session_held()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);

        await world.SelectAsync(world.ConnectionOf(around.Leaver));
        await world.Xo.SettledAsync();

        AssertReleased(world, around);
        var current = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.Equal((SelectedCharacter, around.Leaver.ConnectionId), (current.CharacterId, current.ConnectionId));
        Assert.True(world.Sessions.IsInWorld(current));
        Assert.False(world.Xo.CloseRegistered(around.Leaver.ConnectionId));
    }

    /// <summary>Only a switch on the owner's own connection tells the owner its store closed, first and as required.</summary>
    [Fact]
    public async Task A_same_connection_switch_tells_the_owner_first_and_as_required()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);

        await world.SelectAsync(world.ConnectionOf(around.Leaver));
        await world.Xo.SettledAsync();

        AssertAnnounced(world, around);
        var group = AssertRegistered(world, around, ownerNotice: true);
        var owner = group[0];
        Assert.Equal(around.Leaver.ConnectionId, owner.Connection.ConnectionId);
        Assert.Equal(around.Leaver.WireUserId, Assert.IsType<ExpertStoreClosedMessage>(Assert.Single(owner.Messages)).OwnerUserId);
        Assert.All(group, entry => Assert.Equal(OutboundOutcome.Delivered, world.Xo.Observer.OutcomeOf(entry)));
    }

    /// <summary>XO-5 / DR-10 through the entry: an owner notice that is not delivered skips the rest of the departure.</summary>
    [Fact]
    public async Task A_same_connection_switch_whose_owner_notice_fails_skips_the_rest_of_the_departure()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);
        world.Xo.Transport.Fail(around.Leaver.ConnectionId);

        await world.SelectAsync(world.ConnectionOf(around.Leaver));
        await world.Xo.SettledAsync();

        var group = AssertRegistered(world, around, ownerNotice: true);
        Assert.Equal(OutboundOutcome.Failed, world.Xo.Observer.OutcomeOf(group[0]));
        // The rest of the group is skipped; what was left for the failed owner connection itself is discarded with it.
        Assert.All(group.Skip(1), entry => Assert.Equal(
            entry.Connection.ConnectionId == around.Leaver.ConnectionId ? OutboundOutcome.Discarded : OutboundOutcome.Skipped,
            world.Xo.Observer.OutcomeOf(entry)));
        Assert.Equal(-1, world.Xo.Delivered(around.Visitor.ConnectionId));
        // The stages addressed by character are inside the group too, and skipped with it.
        foreach (var (recipient, stage) in new[]
                 { (around.Friend, "friends"), (around.RecentPartner, "recent-partners"), (around.GuildMate, "guild") })
        {
            var entry = Assert.Single(group, candidate =>
                candidate.Connection.ConnectionId == recipient.ConnectionId && Stage(around, candidate) == stage);
            Assert.Equal(OutboundOutcome.Skipped, world.Xo.Observer.OutcomeOf(entry));
        }
    }

    [Fact]
    public async Task A_same_connection_switch_announces_the_departure_before_the_arrival()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);

        await world.SelectAsync(world.ConnectionOf(around.Leaver));
        await world.Xo.SettledAsync();

        AssertDepartureBeforeArrival(world, around);
    }

    // ---- a selection on another connection ------------------------------------------------------------------------

    [Fact]
    public async Task A_cross_connection_displacement_releases_everything_the_displaced_session_held()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);
        var next = await ConnectAsync(world, "Game:next");

        await world.SelectAsync(next);
        await world.Xo.SettledAsync();

        AssertReleased(world, around);
        var current = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.Equal((SelectedCharacter, next.ConnectionId), (current.CharacterId, current.ConnectionId));
        Assert.True(world.Xo.CloseRegistered(around.Leaver.ConnectionId));
        Assert.False(world.Xo.CloseRegistered(next.ConnectionId));
    }

    [Fact]
    public async Task A_cross_connection_displacement_announces_the_departure_without_an_owner_notice()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);
        var next = await ConnectAsync(world, "Game:next");

        await world.SelectAsync(next);
        await world.Xo.SettledAsync();

        AssertAnnounced(world, around);
        var group = AssertRegistered(world, around, ownerNotice: false);
        Assert.All(group, entry => Assert.Equal(OutboundOutcome.Delivered, world.Xo.Observer.OutcomeOf(entry)));
    }

    [Fact]
    public async Task A_cross_connection_displacement_announces_the_departure_before_the_arrival()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await SurroundAsync(world, SelectingAccount, PreviousCharacter);
        var next = await ConnectAsync(world, "Game:next");

        await world.SelectAsync(next);
        await world.Xo.SettledAsync();

        AssertDepartureBeforeArrival(world, around);
    }

    // ---- what every departure leaves behind -----------------------------------------------------------------------

    /// <summary>The leaver's selection, runtime and every resource it held are gone; what was durable was committed.</summary>
    private static void AssertReleased(SessionDepartureHarness world, Surroundings around)
    {
        var leaver = around.Leaver;
        Assert.Null(world.Sessions.StandingOf(leaver));
        Assert.Null(world.Runtime.PositionOf(leaver));
        Assert.Null(world.Locations.Find(leaver.CharacterId));

        var stored = Assert.Single(world.Positions.Committed);
        Assert.Equal(leaver.CharacterId, stored.Character);
        Assert.Equal(new CharacterPositionState(world.Area.TownId, world.Area.AreaId, 120, 240, 0), stored.Position);
        Assert.Empty(world.Positions.RolledBack);

        Assert.Equal(new Leave(leaver, true, true), Assert.Single(TowerStandIn.LeavesOf(world.IllusionTower)));
        Assert.True(Assert.Single(world.Sinks.Illusion).Changed);
        Assert.Equal(new Leave(leaver, true, true), Assert.Single(TowerStandIn.LeavesOf(world.BossTower)));
        Assert.True(Assert.Single(world.Sinks.Boss).Changed);

        var (seat, reason) = Assert.Single(PvpRoomStandIn.DeparturesOf(world.PvpRooms));
        Assert.Equal(new Leave(leaver, true, true), seat);
        Assert.Equal(PvpDepartureReason.Disconnected, reason);
        Assert.Equal(PvpRoomChangeKind.Left, Assert.Single(world.Sinks.Pvp).Kind);
        Assert.DoesNotContain(world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)), ready => ready.CharacterId == leaver.CharacterId);

        Assert.Equal(PartyKeyKind.Virtual, world.Parties.KeyOf(leaver.CharacterId).Kind);
        var remaining = Assert.IsType<PartyMembershipSnapshot>(
            world.Parties.FindByKey(world.Parties.KeyOf(around.PartyMember.CharacterId)));
        Assert.Equal([around.PartyMember.CharacterId], remaining.Members.Select(member => member.CharacterId));

        Assert.False(world.Stores.HasOpenStore(leaver.CharacterId));
        Assert.Null(world.Stores.Visiting(around.Visitor));
        Assert.Null(world.Conversations.Find(around.Conversation));
        Assert.Null(world.Containers.FindContainer(leaver.CharacterId, InventoryContainerType.Main));
    }

    /// <summary>
    /// The departure's announcements, in order, each to its own audience. Returns them; a selection announces its
    /// arrival after them.
    /// </summary>
    private static IReadOnlyList<(NotificationAudience Audience, object Notification)> AssertAnnounced(
        SessionDepartureHarness world, Surroundings around)
    {
        var leaver = around.Leaver;
        var announced = world.Projections.Published.TakeWhile(entry => Stage(around, entry) is not null).ToArray();
        Assert.Equal(Announced, Collapse(announced.Select(entry => Stage(around, entry)!)));

        var visitors = Single(announced, around, "store-visitors");
        Assert.Equal([around.Visitor], Sessions(visitors.Audience));
        Assert.Equal([(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, leaver.WireUserId)],
            Notices(visitors.Notification));

        var peers = Single(announced, around, "town-peers");
        Assert.Equal([around.Peer], Sessions(peers.Audience));
        Assert.Equal(
            [(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, leaver.WireUserId),
                (SelectedSessionCleanupNoticeKind.TownDeparture, leaver.WireUserId)],
            Notices(peers.Notification));

        Assert.Contains(announced, entry => Stage(around, entry) == "party"
            && Sessions(entry.Audience).Contains(around.PartyMember));

        var raid = Single(announced, around, "raid");
        Assert.Equal([around.RaidMate], Sessions(raid.Audience));

        var conversation = Single(announced, around, "conversation");
        Assert.Equal([around.ConversationPartner], Sessions(conversation.Audience));
        Assert.Equal(leaver, ((ChatConversationLeft)conversation.Notification).Departure.Leaver.Session);

        var friends = Single(announced, around, "friends");
        Assert.Equal([around.Friend.CharacterId], Characters(friends.Audience));
        var offline = (FriendWentOffline)friends.Notification;
        Assert.Equal((leaver.CharacterId, "leaver"), (offline.Character, Encoding.UTF8.GetString(offline.Name)));

        var recent = Single(announced, around, "recent-partners");
        Assert.Equal([around.RecentPartner.CharacterId], Characters(recent.Audience));
        var partner = (RecentPartnerPresenceChanged)recent.Notification;
        Assert.Equal((leaver.CharacterId, "leaver"), (partner.Character, Encoding.UTF8.GetString(partner.DepartedName!)));

        var guild = Single(announced, around, "guild");
        Assert.Equal([around.GuildMate.CharacterId], Characters(guild.Audience));
        Assert.Equal(leaver.CharacterId, ((GuildMemberPresenceChanged)guild.Notification).Character);
        return announced;
    }

    /// <summary>
    /// The departure's entries in the real outbox: one ordered group, numbered in registration order, the owner's
    /// notice first when there is one, each stage with its own delivery class.
    /// </summary>
    private static IReadOnlyList<OutboundEntry> AssertRegistered(
        SessionDepartureHarness world, Surroundings around, bool ownerNotice)
    {
        var entries = world.Xo.Recorder.Entries;
        var group = entries.Single(entry => entry.Connection.ConnectionId == around.Visitor.ConnectionId
            && Named(entry) == nameof(SessionCleanupAnnounced)).Order!.Value.Group;
        var registered = entries.Where(entry => Equals(entry.Order?.Group, group)).ToArray();

        Assert.Equal(Enumerable.Range(1, registered.Length), registered.Select(entry => entry.Order!.Value.Sequence));
        Assert.Equal(ownerNotice ? ["owner", .. Registered] : Registered,
            Collapse(registered.Select(entry => Stage(around, entry))));
        Assert.All(registered, entry => Assert.Equal(DeliveryOf[Stage(around, entry)], entry.Delivery));
        Assert.Equal(ownerNotice ? 1 : 0, entries.Count(entry => Named(entry) == nameof(ExpertStoreClosedMessage)));
        return registered;
    }

    /// <summary>
    /// The replaced session's town peer and friend hear it leave before they hear the selected character arrive,
    /// both in what was announced and in what their connections were registered.
    /// </summary>
    private static void AssertDepartureBeforeArrival(SessionDepartureHarness world, Surroundings around)
    {
        var announced = AssertAnnounced(world, around);
        var published = world.Projections.Published.ToList();
        var arrival = published.FindIndex(entry => entry.Notification is TownParticipantPublished);
        Assert.True(arrival >= announced.Count, $"the town arrival was announced at {arrival}, inside the departure");
        Assert.Equal([around.Peer], Sessions(published[arrival].Audience));
        var online = published.FindIndex(entry => entry.Notification is FriendCameOnline);
        Assert.True(online > arrival, $"the friend heard of the arrival at {online}");
        Assert.Equal([around.Friend.CharacterId], Characters(published[online].Audience));
        Assert.Equal(SelectedCharacter, ((FriendCameOnline)published[online].Notification).Character);

        Assert.Equal([nameof(SessionCleanupAnnounced), "PartyRosterChanged", nameof(TownParticipantPublished)],
            Collapse(world.Xo.Messages(around.Peer.ConnectionId).Select(message => ((XoProjected)message).Notification)));
        var friendHeard = world.Xo.Messages(around.Friend.ConnectionId).Select(message => ((XoProjected)message).Notification).ToList();
        Assert.True(friendHeard.IndexOf(nameof(FriendWentOffline)) >= 0
            && friendHeard.IndexOf(nameof(FriendWentOffline)) < friendHeard.IndexOf(nameof(FriendCameOnline)),
            $"the friend's connection was registered {string.Join(", ", friendHeard)}");

        // Nothing of the departure is announced again once the arrival has begun.
        Assert.DoesNotContain(published.Skip(announced.Count),
            entry => Stage(around, entry) is { } stage && stage != "party");
    }

    // ---- reading what was recorded --------------------------------------------------------------------------------

    private static async Task<Surroundings> SurroundAsync(SessionDepartureHarness world, AccountId account, CharacterId character)
    {
        Surroundings around = null!;
        await world.RunAsync(() =>
        {
            around = world.Surround(world.Enter(account, character, "Game:leaver", world.Area));
            // The friend keeps the character a selection brings in too, so it hears both the departure and the arrival.
            world.Relations.Keep(around.Friend.CharacterId, SelectedCharacter, CharacterRelationKind.Friend);
        });
        return around;
    }

    private static async Task<NetworkConnectionContext> ConnectAsync(SessionDepartureHarness world, string connection)
    {
        NetworkConnectionContext context = null!;
        await world.RunAsync(() => context = world.Connect(connection, SelectingAccount));
        return context;
    }

    /// <summary>Which departure stage an announcement belongs to; null for anything else.</summary>
    private static string? Stage(Surroundings around, (NotificationAudience Audience, object Notification) entry) =>
        entry.Notification switch
        {
            SessionCleanupAnnounced when Sessions(entry.Audience).SequenceEqual([around.Visitor]) => "store-visitors",
            SessionCleanupAnnounced when Sessions(entry.Audience).SequenceEqual([around.Peer]) => "town-peers",
            var party when party.GetType().Name.StartsWith("Party", StringComparison.Ordinal) => "party",
            AntonRaidRecruitmentChanged => "raid",
            ChatConversationLeft => "conversation",
            FriendWentOffline => "friends",
            RecentPartnerPresenceChanged { DepartedName: not null } => "recent-partners",
            GuildMemberPresenceChanged { Channel: 0 } => "guild",
            _ => null,
        };

    /// <summary>Which departure stage a registered entry belongs to.</summary>
    private static string Stage(Surroundings around, OutboundEntry entry) => Named(entry) switch
    {
        nameof(ExpertStoreClosedMessage) when entry.Connection.ConnectionId == around.Leaver.ConnectionId => "owner",
        nameof(SessionCleanupAnnounced) when entry.Connection.ConnectionId == around.Visitor.ConnectionId => "store-visitors",
        nameof(SessionCleanupAnnounced) when entry.Connection.ConnectionId == around.Peer.ConnectionId => "town-peers",
        var party when party.StartsWith("Party", StringComparison.Ordinal) => "party",
        nameof(AntonRaidRecruitmentChanged) => "raid",
        nameof(ChatConversationLeft) => "conversation",
        nameof(FriendWentOffline) => "friends",
        nameof(RecentPartnerPresenceChanged) => "recent-partners",
        nameof(GuildMemberPresenceChanged) => "guild",
        var other => other,
    };

    private static (NotificationAudience Audience, object Notification) Single(
        IEnumerable<(NotificationAudience Audience, object Notification)> announced, Surroundings around, string stage) =>
        Assert.Single(announced, entry => Stage(around, entry) == stage);

    private static string Named(OutboundEntry entry) => string.Join(",",
        entry.Messages.Select(message => message is XoProjected projected ? projected.Notification : message.GetType().Name));

    private static IReadOnlyList<SelectedSessionIdentity> Sessions(NotificationAudience audience) =>
        audience is NotificationAudience.TheseSessions sessions ? [.. sessions.Sessions] : [];

    private static IReadOnlyList<CharacterId> Characters(NotificationAudience audience) =>
        [.. Assert.IsType<NotificationAudience.TheseCharacters>(audience).CharacterIds];

    private static IReadOnlyList<(SelectedSessionCleanupNoticeKind, ushort)> Notices(object notification) =>
        [.. ((SessionCleanupAnnounced)notification).Notices.Select(notice => (notice.Kind, notice.UserId))];

    /// <summary>The labels with each run of repeats folded into one.</summary>
    private static string[] Collapse(IEnumerable<string> labels) =>
        [.. labels.Where((label, index) => index == 0 || labels.ElementAt(index - 1) != label)];
}
