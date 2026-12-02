using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Tests.Outbox;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// What a character selection does when it enters the world, driven through the whole selection command: the frames the
/// selected character is sent, in order; the frames everyone else is sent, to whom and in which order across them; and
/// the domain writes the entry makes, in order.
/// </summary>
/// <remarks>
/// <para>
/// These cases pin the entry as it is today so that changing how it is composed cannot change it unnoticed. Each case
/// reads only the frames the real outbox registered (<see cref="XoDelivery"/>), the domain state left behind and what the
/// harness's domain stand-ins recorded in <see cref="SessionDepartureHarness.EntryLedger"/>; nothing of the command's
/// own steps, work units or stage types. The selection's composition lives in
/// <see cref="SessionDepartureHarness.SelectAsync"/>.
/// </para>
/// <para>
/// The selected character enters on a fresh connection with the production entry batch and every conditional branch
/// the options can turn on. Around it stand a town peer in its area, a friend and a recent partner who keep it, a guild
/// mate, and a duellist ready in the duel lobby.
/// </para>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionEntryCharacterizationTests
{
    private const string Self = "self";

    // ---- the selected character's own frames, as fragments in the order they are registered ----------------------

    /// <summary>
    /// The entry batch for a guild member with a career-change record, NPC favor, a guild attribute bonus and a
    /// total-match team: the production batch with the duel record and team after the hotkeys, the guild rank and career
    /// record after the user state, NPC favor after the town-ready frame and the guild buff last.
    /// </summary>
    private static readonly string[] FeatureEntryBatch =
    [
        "CharacterEntryAcceptedMessage", "CurrentUserStateMessage", "GuildMemberInfoMessage", "CharacterManageInfoMessage",
        "TitleBookStateMessage", "TitleBookStateMessage", "TitleBookStateMessage", "TitleBookStateMessage", "TitleBookStateMessage",
        "StoryBookInfoMessage", "AchievementStateMessage", "AvailableQuestListMessage", "QuestVisibilityMessage", "SkillStateMessage",
        "CreatureListMessage", "ExtendedUserStateMessage", "UserStateBaselineMessage", "VillageObjectListMessage",
        "DungeonPermissionStateMessage",
        "InventorySnapshotMessage", "InventorySnapshotMessage", "InventorySnapshotMessage", "InventorySnapshotMessage",
        "InventorySnapshotMessage", "InventorySnapshotMessage",
        "EpicBookStateMessage", "UsableCountBaselineMessage", "DailyChallengeStateMessage", "AccountGameOptionsMessage",
        "HotkeyStateMessage", "PvpRecordMessage", "PvpTotalMatchTeamInfo",
        "EventInformationMessage", "WeeklyAttendanceStateMessage", "CharacterOptionStateMessage", "SecondaryNoticeStateMessage",
        "SkillPointSlotStateMessage", "ItemCooldownStateMessage", "ItemEffectStateMessage", "ClientEffectBaselineMessage",
        "CollectionBoxCompatibilityMessage", "CollectionBoxCompatibilityMessage", "BossTowerBaselineMessage", "RentalStateMessage",
        "EquipmentLockStateMessage", "ExpertJobStateMessage", "DailyReviveCoinStateMessage", "CubeProgressionStateMessage",
        "CoupleRoomEmptyCompatibilityMessage", "WeddingInfoMessage", "CapsuleStateMessage", "ChampionBreakStateMessage",
        "IpGnoLimitStateMessage", "GoldLimitStateMessage", "FatigueAccelerationStateMessage", "MailboxStateMessage",
        "PvpMissionStateMessage", "DailyScheduleStateMessage", "DailyScheduleStateMessage", "DailyScheduleStateMessage",
        "PcRoomPlayTimeStateMessage", "PartyBaselineMessage", "PurchaseRestrictionCompatibilityMessage", "EntryMarkerMessage",
        "TownReadyStateMessage", "NpcFavorPointInfo", "MercenarySupportStateMessage", "CeraBalanceStateMessage",
        "FriendListStateMessage", "BlacklistListStateMessage", "CharacterPositionStateMessage", "CharacterBuffAdded",
    ];

    /// <summary>The same batch for a character with none of those: no team, career record, favor or buff.</summary>
    private static readonly string[] PlainEntryBatch =
    [
        .. FeatureEntryBatch.Where(label => label is not ("PvpTotalMatchTeamInfo" or "CharacterManageInfoMessage"
            or "NpcFavorPointInfo" or "CharacterBuffAdded")),
    ];

    /// <summary>The daily refill's committed bag change, right after the batch's last frame.</summary>
    private static readonly string[] RefillDelta = ["InventoryDeltaMessage"];

    /// <summary>The pre-publication frames with the roster refreshed and a non-zero mood behind it.</summary>
    private static readonly string[] PrePublicationWithRosterAndMood =
        ["UserVisibilityMessage", "CloneTitleStateMessage", "AccountRosterStateMessage", "HonorProgressStateMessage", "CurrentUserStateMessage"];

    private static readonly string[] RuinsSelection =
        ["RuinsByteNotification", "RuinsByteNotification", "RuinsLicenseNotification", "RuinsByteNotification"];

    /// <summary>
    /// What the newcomer is told of the town area it arrives in. The peer there reads as the selected character's own
    /// entry view (the harness's current views), so with a non-zero mood its mood state comes last.
    /// </summary>
    private static readonly string[] TownNewcomer =
    [
        "CurrentUserStateMessage", "TownReadyStateMessage", "UserVisibilityMessage", "UserAreaNotification",
        "AreaUsersNotification", "CurrentUserStateMessage",
    ];

    private static readonly string[] Quotas = [.. Enumerable.Repeat(nameof(UsageQuotaViewChanged), 8)];

    /// <summary>Everything after the duel lobby, with every optional frame present.</summary>
    private static readonly string[] FeatureTail =
    [
        "TrailingEquipmentLockSnapshotMessage", "AcceptedQuestProgressMessage", "PetRevivalStateMessage",
        "WeaknessProjectionNotification", "PremiumServiceStateMessage", "ItemUsageCountMessage", .. Quotas,
        "SaoCurrentFloorNotification", "LotteryCounterStateMessage", "GuildInfoPanel", "InventoryDeltaMessage",
        "ExperienceNotification", "GuildDungeonInfoMessage", "GuildVolunteerNotice", "GuildVolunteerNotice",
    ];

    /// <summary>The domain writes, in the order the entry makes them, for a guild member with three ticket refills.</summary>
    private static readonly string[] FeatureWrites =
    [
        "expired-items", "puppets", "housing", "prepare", "refill", "publish", "ruins-recover",
        "ticket:Tau", "ticket:Southern", "ticket:BossTower", "hotkeys", "quest", "pet",
        "attendance", "monthly-attendance", "contribution",
    ];

    /// <summary>
    /// The ledger labels that are domain writes. Reads (ruins selection, SAO, guild panel, guild dungeon, growth capsule,
    /// volunteers, duel lobby reads) are left out: their timing is pinned only through the frames they produce.
    /// </summary>
    private static readonly HashSet<string> WriteLabels =
    [
        "expired-items", "puppets", "housing", "prepare", "refill", "publish", "pvp-ready", "ruins-recover",
        "ticket:Tau", "ticket:Southern", "ticket:BossTower", "hotkeys", "quest", "pet",
        "attendance", "monthly-attendance", "contribution",
    ];

    // ---- the general channel --------------------------------------------------------------------------------------

    /// <summary>
    /// RQ-001 (2): every conditional part of the selected character's own sequence on the general channel -- guild member,
    /// quest change, pet revival, refill delta, roster refresh with mood, ruins selection, SAO, growth capsule, lottery.
    /// </summary>
    [Fact]
    public async Task A_full_entry_sends_the_selected_character_every_frame_in_the_reference_order()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around));
        await world.Xo.SettledAsync();

        Assert.Equal(
            [.. FeatureEntryBatch, .. RefillDelta, .. PrePublicationWithRosterAndMood, .. RuinsSelection, .. TownNewcomer,
                "AntonRaidSessionArrived", .. FeatureTail],
            Frames(world, around.Next.ConnectionId));

        var frames = world.Xo.Messages(around.Next.ConnectionId);
        var refill = Assert.IsType<InventoryDeltaMessage>(frames[FeatureEntryBatch.Length]);
        Assert.Equal((InventoryContainerType.Main, 3, 1001),
            (refill.ContainerType, Assert.Single(refill.Items).SlotIndex, Assert.Single(refill.Items).Core.ItemId));
        Assert.Equal(77, Assert.Single(Assert.Single(frames.OfType<AcceptedQuestProgressMessage>()).Quests).QuestId);
        Assert.Equal(88, Assert.Single(frames.OfType<PetRevivalStateMessage>()).State.CreatureKey);
        Assert.Equal(1234u, Assert.Single(frames.OfType<ExperienceNotification>()).GrowthCapsuleExperience);
        var contribution = Assert.IsType<InventoryDeltaMessage>(frames[^5]);
        Assert.Equal((InventoryContainerType.Main, 65, 1001),
            (contribution.ContainerType, Assert.Single(contribution.Items).SlotIndex, Assert.Single(contribution.Items).Core.ItemId));

        var session = AssertEntered(world, around.Next);
        var quotas = world.Projections.Published.Where(entry => entry.Notification is UsageQuotaViewChanged).ToArray();
        Assert.Equal(
            [UsageQuotaFamily.DimensionDungeon, UsageQuotaFamily.MirrorDungeon, UsageQuotaFamily.DespairTower,
                UsageQuotaFamily.AltarDungeon, UsageQuotaFamily.TournamentDungeon, UsageQuotaFamily.HerasDungeon,
                UsageQuotaFamily.LostLand, UsageQuotaFamily.GoldSilverHorn],
            quotas.Select(entry => ((UsageQuotaViewChanged)entry.Notification).Family));
        Assert.All(quotas, entry => Assert.Equal([session], Sessions(entry.Audience)));
    }

    /// <summary>RQ-001 (2): the domain writes the entry makes, in order: expired items through the guild contribution.</summary>
    [Fact]
    public async Task A_full_entry_makes_its_domain_writes_in_order()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around));
        await world.Xo.SettledAsync();

        Assert.Equal(FeatureWrites, Writes(world));
    }

    /// <summary>Without any optional branch the selected character's sequence has none of their frames.</summary>
    [Fact]
    public async Task A_plain_entry_sends_only_the_unconditional_frames()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: new SessionEntryOptions { RealEntryBatch = true });
        await world.Xo.SettledAsync();

        Assert.Equal(
            [.. PlainEntryBatch, "UserVisibilityMessage", "CloneTitleStateMessage", "AccountRosterStateMessage",
                "HonorProgressStateMessage", .. TownNewcomer[..^1], "AntonRaidSessionArrived",
                "TrailingEquipmentLockSnapshotMessage", "WeaknessProjectionNotification", "PremiumServiceStateMessage",
                "ItemUsageCountMessage", .. Quotas, "GuildDungeonInfoMessage"],
            Frames(world, around.Next.ConnectionId));
        Assert.Equal(["expired-items", "puppets", "housing", "prepare", "refill", "publish", "ruins-recover", "hotkeys", "quest", "pet"],
            Writes(world));
        Assert.Equal([nameof(Protocol.Game.TownProjection.TownParticipantPublished)], Frames(world, around.Peer.ConnectionId));
        Assert.Equal([nameof(FriendCameOnline)], Frames(world, around.Friend.ConnectionId));
        Assert.Equal([nameof(RecentPartnerPresenceChanged)], Frames(world, around.Recent.ConnectionId));
        Assert.Empty(Frames(world, around.Mate.ConnectionId));
        AssertEntered(world, around.Next);
    }

    /// <summary>
    /// RQ-001 (2): who else hears the entry -- the town peer, the friend, the recent partner, the guild mate (arrival,
    /// then attendance panel) -- and where each of their frames falls among the selected character's own.
    /// </summary>
    [Fact]
    public async Task A_full_entry_tells_everyone_else_in_one_order_across_audiences()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around));
        await world.Xo.SettledAsync();

        var timeline = Timeline(world, around);
        var first = timeline.FindIndex(entry => !entry.StartsWith(Self + ":", StringComparison.Ordinal));
        Assert.Equal(
            [
                "peer:TownParticipantPublished", "self:AntonRaidSessionArrived",
                "friend:FriendCameOnline", "recent:RecentPartnerPresenceChanged", "mate:GuildMemberPresenceChanged",
                .. FeatureTail.Take(FeatureTail.Length - 6).Select(label => $"self:{label}"),
                "self:GuildInfoPanel", "mate:GuildInfoPanel",
                "self:InventoryDeltaMessage", "self:ExperienceNotification", "self:GuildDungeonInfoMessage",
                "self:GuildVolunteerNotice", "self:GuildVolunteerNotice",
            ],
            timeline.Skip(first));
        Assert.All(timeline.Take(first), entry => Assert.StartsWith(Self + ":", entry));
        Assert.Empty(Frames(world, around.Duelist.ConnectionId));

        var session = world.Sessions.Find(SelectingAccount)!;
        var published = world.Projections.Published.Where(entry => entry.Notification is not UsageQuotaViewChanged).ToArray();
        Assert.Equal(
            [
                nameof(Protocol.Game.TownProjection.TownParticipantPublished), "AntonRaidSessionArrived", nameof(FriendCameOnline),
                nameof(RecentPartnerPresenceChanged), nameof(Protocol.Game.GuildPresence.GuildMemberPresenceChanged), "GuildInfoPanel",
            ],
            published.Select(entry => entry.Notification.GetType().Name));
        Assert.Equal([around.Peer], Sessions(published[0].Audience));
        Assert.Equal([session], Sessions(published[1].Audience));
        Assert.Equal([around.Friend.CharacterId], Characters(published[2].Audience));
        Assert.Equal(SelectedCharacter, ((FriendCameOnline)published[2].Notification).Character);
        Assert.Equal([around.Recent.CharacterId], Characters(published[3].Audience));
        Assert.Equal([around.Mate.CharacterId], Characters(published[4].Audience));
        Assert.Equal((byte)StubChannelEntryPolicyChannel,
            ((Protocol.Game.GuildPresence.GuildMemberPresenceChanged)published[4].Notification).Channel);
        Assert.Equal([SelectedCharacter, around.Mate.CharacterId], Characters(published[5].Audience));
    }

    /// <summary>
    /// RQ-001 (2): when recording attendance changes nothing, the guild member is sent its own guild panel and the guild
    /// hall stage where the attendance panel would be, and its guild mate is sent no panel.
    /// </summary>
    [Fact]
    public async Task An_unchanged_guild_attendance_sends_only_the_members_own_panel()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around) with { GuildAttendanceChanged = false });
        await world.Xo.SettledAsync();

        Assert.Equal(
            [.. FeatureEntryBatch, .. RefillDelta, .. PrePublicationWithRosterAndMood, .. RuinsSelection, .. TownNewcomer,
                "AntonRaidSessionArrived",
                .. FeatureTail.Select(label => label == "GuildInfoPanel" ? ["GuildInfoMessage", "GuildHallInfoMessage"] : new[] { label })
                    .SelectMany(labels => labels)],
            Frames(world, around.Next.ConnectionId));
        Assert.Equal([nameof(Protocol.Game.GuildPresence.GuildMemberPresenceChanged)], Frames(world, around.Mate.ConnectionId));
        Assert.DoesNotContain(world.Projections.Published, entry => entry.Notification.GetType().Name == "GuildInfoPanel");
        Assert.Equal(FeatureWrites, Writes(world));
    }

    // ---- the duel and raid channels -------------------------------------------------------------------------------

    /// <summary>
    /// RQ-001 (2): on a total-match duel channel the selected character gets the lobby snapshot, its team's candidates,
    /// the daily missions and the colosseum context after its arrival notices; the ready duellist hears it join; and the
    /// lobby's ready set holds the new session.
    /// </summary>
    [Fact]
    public async Task A_duel_entry_sends_the_lobby_and_announces_the_newcomer_to_ready_duellists()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around) with { Channel = ChannelEntryKind.TotalMatchDuel });
        await world.Xo.SettledAsync();

        Assert.Equal(
            [.. FeatureEntryBatch, .. RefillDelta, .. PrePublicationWithRosterAndMood, .. RuinsSelection, .. TownNewcomer,
                "AntonRaidSessionArrived",
                "PvpLobbySnapshotMessage", "PvpTotalMatchCharacterInfo", "PvpDailyMissionList", "ColosseumContextNotice",
                .. FeatureTail],
            Frames(world, around.Next.ConnectionId));

        var timeline = Timeline(world, around);
        var newcomer = timeline.IndexOf("duelist:PvpParticipantPublished");
        Assert.Equal("self:ColosseumContextNotice", timeline[newcomer - 1]);
        Assert.Equal("self:TrailingEquipmentLockSnapshotMessage", timeline[newcomer + 1]);
        Assert.Equal([nameof(Protocol.Game.SelectCharacter.PvpParticipantPublished)], Frames(world, around.Duelist.ConnectionId));
        var published = Assert.Single(world.Projections.Published,
            entry => entry.Notification is Protocol.Game.SelectCharacter.PvpParticipantPublished);
        Assert.Equal([around.Duelist.CharacterId], Characters(published.Audience));

        var session = AssertEntered(world, around.Next);
        Assert.Equal([around.Duelist.CharacterId, SelectedCharacter],
            world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)).Select(ready => ready.CharacterId).OrderBy(character => character.Value));
        Assert.Contains(world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)), ready => ready.Session == session);
        Assert.Equal([.. FeatureWrites[..11], "pvp-ready", .. FeatureWrites[11..]], Writes(world));
    }

    /// <summary>
    /// A duel entry that completes a pending representative switch keeps the roster the switch already sent: the
    /// pre-publication frames carry neither the roster nor the mood state behind it.
    /// </summary>
    [Fact]
    public async Task A_duel_entry_completing_a_representative_switch_does_not_refresh_the_roster()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around) with
        {
            Channel = ChannelEntryKind.TotalMatchDuel,
            RepresentativeSwitchPending = true,
        });
        await world.Xo.SettledAsync();

        var frames = Frames(world, around.Next.ConnectionId);
        Assert.Equal(["UserVisibilityMessage", "CloneTitleStateMessage", "HonorProgressStateMessage"],
            frames.Skip(FeatureEntryBatch.Length + RefillDelta.Length).Take(3));
        Assert.Equal(RuinsSelection, frames.Skip(FeatureEntryBatch.Length + RefillDelta.Length + 3).Take(RuinsSelection.Length));
        Assert.DoesNotContain("AccountRosterStateMessage", frames);
    }

    /// <summary>RQ-001 (2): on a raid channel the town arrival comes right before the session arrival.</summary>
    [Fact]
    public async Task A_raid_entry_sends_the_raid_town_arrival_before_the_session_arrival()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around) with { Channel = ChannelEntryKind.Raid });
        await world.Xo.SettledAsync();

        Assert.Equal(
            [.. FeatureEntryBatch, .. RefillDelta, .. PrePublicationWithRosterAndMood, .. RuinsSelection, .. TownNewcomer,
                "AntonRaidTownArrived", "AntonRaidSessionArrived", .. FeatureTail],
            Frames(world, around.Next.ConnectionId));
        var timeline = Timeline(world, around);
        Assert.Equal(["peer:TownParticipantPublished", "self:AntonRaidTownArrived", "self:AntonRaidSessionArrived", "friend:FriendCameOnline"],
            timeline.Skip(timeline.IndexOf("peer:TownParticipantPublished")).Take(4));
        AssertEntered(world, around.Next);
        Assert.Equal(FeatureWrites, Writes(world));
    }

    // ---- frames after the completion marker turned off --------------------------------------------------------------

    /// <summary>
    /// RQ-001 (2): with the post-marker frames off, the selected character is sent the entry batch and, of everything
    /// after it, only the guild attendance panel and the contribution grant; the town peer and the ready duellist hear
    /// nothing and the lobby does not mark the session ready; the friend, recent partner and guild mate still hear it
    /// arrive; and every domain write except the duel readiness and the volunteer read still happens.
    /// </summary>
    [Fact]
    public async Task An_entry_without_post_marker_frames_sends_the_batch_and_still_writes()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var around = await StandAsync(world);

        await world.SelectAsync(around.Next, entry: Everything(around) with
        {
            Channel = ChannelEntryKind.TotalMatchDuel,
            TailFrames = false,
        });
        await world.Xo.SettledAsync();

        Assert.Equal([.. FeatureEntryBatch, "GuildInfoPanel", "InventoryDeltaMessage"], Frames(world, around.Next.ConnectionId));
        Assert.Equal(
            ["friend:FriendCameOnline", "recent:RecentPartnerPresenceChanged", "mate:GuildMemberPresenceChanged",
                "self:GuildInfoPanel", "mate:GuildInfoPanel", "self:InventoryDeltaMessage"],
            Timeline(world, around).Skip(FeatureEntryBatch.Length));
        Assert.Empty(Frames(world, around.Peer.ConnectionId));
        Assert.Empty(Frames(world, around.Duelist.ConnectionId));

        AssertEntered(world, around.Next);
        Assert.Equal([around.Duelist.CharacterId],
            world.Lobby.ReadyOn(ListenerPort, new CharacterId(0)).Select(ready => ready.CharacterId));
        Assert.Equal(
            ["expired-items", "puppets", "housing", "prepare", "refill", "publish", "ruins-recover",
                "ticket:Tau", "ticket:Southern", "ticket:BossTower", "hotkeys", "quest", "pet",
                "attendance", "monthly-attendance", "contribution"],
            Writes(world));
    }

    // ---- a selection that replaces a session ----------------------------------------------------------------------

    /// <summary>
    /// RQ-001 (2): on the owner's own connection, every frame of the replaced session's departure -- the owner's required
    /// notice and the peers' announcements -- is registered before the first frame of the new session's entry.
    /// </summary>
    [Fact]
    public async Task A_same_connection_switch_registers_the_whole_departure_before_the_entry()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var leaver = await SurroundAsync(world);

        await world.SelectAsync(world.ConnectionOf(leaver), entry: new SessionEntryOptions { RealEntryBatch = true });
        await world.Xo.SettledAsync();

        var (departure, entry) = AssertDepartureBeforeEntry(world, leaver.ConnectionId);
        Assert.Equal(leaver.ConnectionId, departure[0].Connection.ConnectionId);
        Assert.IsType<ExpertStoreClosedMessage>(Assert.Single(departure[0].Messages));
        Assert.IsType<CharacterEntryAcceptedMessage>(entry.Messages[0]);
    }

    /// <summary>RQ-001 (2): on another connection, the displaced session's whole departure precedes the new entry.</summary>
    [Fact]
    public async Task A_cross_connection_displacement_registers_the_whole_departure_before_the_entry()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        _ = await SurroundAsync(world);
        NetworkConnectionContext next = null!;
        await world.RunAsync(() => next = world.Connect("Game:next", SelectingAccount));

        await world.SelectAsync(next, entry: new SessionEntryOptions { RealEntryBatch = true });
        await world.Xo.SettledAsync();

        var (_, entry) = AssertDepartureBeforeEntry(world, next.ConnectionId);
        Assert.IsType<CharacterEntryAcceptedMessage>(entry.Messages[0]);
    }

    // ---- the world ------------------------------------------------------------------------------------------------

    private static readonly CharacterId PreviousCharacter = new(500);

    /// <summary>The general channel id the stub channel policy resolves, which the guild arrival carries.</summary>
    private const int StubChannelEntryPolicyChannel = 11;

    /// <summary>Who stands around the selection, and the fresh connection it is made on.</summary>
    private sealed record Bystanders(
        SelectedSessionIdentity Peer, SelectedSessionIdentity Friend, SelectedSessionIdentity Recent,
        SelectedSessionIdentity Mate, SelectedSessionIdentity Duelist, NetworkConnectionContext Next);

    private static async Task<Bystanders> StandAsync(SessionDepartureHarness world)
    {
        Bystanders around = null!;
        await world.RunAsync(() =>
        {
            var peer = world.Enter(11, "Game:peer", world.Area);
            var friend = world.Enter(15, "Game:friend", world.Elsewhere);
            var recent = world.Enter(16, "Game:recent", world.Elsewhere);
            var mate = world.Enter(17, "Game:guild", world.Elsewhere);
            var duelist = world.Enter(19, "Game:duelist", world.Elsewhere);
            world.Lobby.MarkReady(new(duelist.CharacterId, ListenerPort, duelist));
            world.Relations.Keep(friend.CharacterId, SelectedCharacter, CharacterRelationKind.Friend)
                .Keep(recent.CharacterId, SelectedCharacter, CharacterRelationKind.RecentPartner);
            around = new Bystanders(peer, friend, recent, mate, duelist, world.Connect("Game:next", SelectingAccount));
        });
        return around;
    }

    /// <summary>Every optional branch of the entry on the general channel.</summary>
    private static SessionEntryOptions Everything(Bystanders around) => new()
    {
        RealEntryBatch = true,
        FeatureEntryFrames = true,
        GuildMates = [around.Mate],
        QuestChange = true,
        PetRevival = true,
        RefillCommits = true,
        Mood = 3,
        RuinsSelection = true,
        SaoProgress = true,
        GrowthCapsule = true,
        LotteryCounter = true,
        TotalMatchRepresentative = true,
        TicketRefills = ["Tau", "Southern", "BossTower"],
    };

    /// <summary>The account's previous session in the shared area, holding everything a departure announces.</summary>
    private static async Task<SelectedSessionIdentity> SurroundAsync(SessionDepartureHarness world)
    {
        SelectedSessionIdentity leaver = null!;
        await world.RunAsync(() =>
        {
            leaver = world.Enter(SelectingAccount, PreviousCharacter, "Game:leaver", world.Area);
            _ = world.Surround(leaver);
        });
        return leaver;
    }

    /// <summary>The selected session is current on the connection, in the world and standing in its spawn area.</summary>
    private static SelectedSessionIdentity AssertEntered(SessionDepartureHarness world, NetworkConnectionContext connection)
    {
        var session = Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount));
        Assert.Equal((SelectedCharacter, connection.ConnectionId), (session.CharacterId, session.ConnectionId));
        Assert.True(world.Sessions.IsInWorld(session));
        Assert.Equal(world.Area, world.Locations.Find(SelectedCharacter)?.Area);
        Assert.False(world.Xo.CloseRegistered(connection.ConnectionId));
        return session;
    }

    /// <summary>
    /// The departure's ordered group, and the first entry registered on <paramref name="selecting"/> outside it: every
    /// entry of the group was registered before that one.
    /// </summary>
    private static (IReadOnlyList<OutboundEntry> Departure, OutboundEntry Entry) AssertDepartureBeforeEntry(
        SessionDepartureHarness world, NetworkConnectionId selecting)
    {
        var entries = world.Xo.Recorder.Entries.ToList();
        var group = entries.First(entry => !entry.IsClose
            && entry.Messages.Any(message => message is XoProjected { Notification: nameof(SessionCleanupAnnounced) })).Order!.Value.Group;
        var departure = entries.Where(entry => Equals(entry.Order?.Group, group)).ToArray();
        var entry = entries.First(entry => !entry.IsClose && entry.Connection.ConnectionId == selecting
            && !Equals(entry.Order?.Group, group));
        Assert.NotEmpty(departure);
        Assert.All(departure, member => Assert.True(entries.IndexOf(member) < entries.IndexOf(entry),
            $"departure entry {entries.IndexOf(member)} was registered after the entry's first frame at {entries.IndexOf(entry)}"));
        return (departure, entry);
    }

    // ---- reading what was recorded --------------------------------------------------------------------------------

    /// <summary>The frames registered for a connection, by message type or projected notification, in order.</summary>
    private static IReadOnlyList<string> Frames(SessionDepartureHarness world, NetworkConnectionId connection) =>
        [.. world.Xo.Messages(connection).Select(Label)];

    /// <summary>Every frame registered for anyone, as <c>recipient:frame</c>, in registration order.</summary>
    private static List<string> Timeline(SessionDepartureHarness world, Bystanders around)
    {
        var names = new Dictionary<NetworkConnectionId, string>
        {
            [around.Next.ConnectionId] = Self,
            [around.Peer.ConnectionId] = "peer",
            [around.Friend.ConnectionId] = "friend",
            [around.Recent.ConnectionId] = "recent",
            [around.Mate.ConnectionId] = "mate",
            [around.Duelist.ConnectionId] = "duelist",
        };
        return [.. world.Xo.Recorder.Entries.Where(entry => !entry.IsClose).SelectMany(entry =>
            entry.Messages.Select(message => $"{names[entry.Connection.ConnectionId]}:{Label(message)}"))];
    }

    /// <summary>The domain writes the stand-ins recorded, in call order.</summary>
    private static IReadOnlyList<string> Writes(SessionDepartureHarness world) =>
        [.. world.EntryLedger.Where(WriteLabels.Contains)];

    private static string Label(IServerNetworkMessage message) =>
        message is XoProjected projected ? projected.Notification : message.GetType().Name;

    private static IReadOnlyList<SelectedSessionIdentity> Sessions(NotificationAudience audience) =>
        [.. Assert.IsType<NotificationAudience.TheseSessions>(audience).Sessions];

    private static IReadOnlyList<CharacterId> Characters(NotificationAudience audience) =>
        [.. Assert.IsType<NotificationAudience.TheseCharacters>(audience).CharacterIds];
}
