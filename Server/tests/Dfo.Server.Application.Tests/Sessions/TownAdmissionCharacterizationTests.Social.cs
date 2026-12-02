using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Data.World;
using TownWorld = Dfo.Server.Application.Tests.Sessions.TownAdmissionCharacterizationWorld;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>The social points: career change (P9), street assault (P10, P11), trade (P12), matchmaking (P15), raid recruitment (P16) and guild party teleport (P17).</summary>
public sealed partial class TownAdmissionCharacterizationTests
{
    // ---- P9 CareerChangeDomainService.ChangeAsync ----------------------------------------------------------------
    // Every character here is unadvanced, so a change that gets past the place and trade checks stops at Unadvanced.

    [Fact]
    public async Task P9_a_participation_refuses_a_career_change_as_wrong_place()
    {
        using var world = new TownWorld();
        var session = world.Join();
        Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(session));
        await world.Run(() => DungeonAdmissionCharacterizationTests.Claim(world.Services, session.CharacterId, DungeonParticipationMode.Ordinary));

        Assert.Equal(CareerChangeStatus.WrongPlace, await world.ChangeCareer(session));
    }

    /// <summary>P9, A2: the career change asks the trade only once it is accepted; an invitation still unanswered does not refuse it.</summary>
    [Fact]
    public async Task P9_A2_only_an_accepted_trade_refuses_a_career_change_as_trading()
    {
        using var world = new TownWorld();
        var (invited, invitee) = (world.Join(), world.Join());
        var (accepted, partner) = (world.Join(), world.Join());
        world.Trade(invited, invitee, accepted: false);
        world.Trade(accepted, partner, accepted: true);

        Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(invited));
        Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(invitee));
        Assert.Equal(CareerChangeStatus.Trading, await world.ChangeCareer(accepted));
        Assert.Equal(CareerChangeStatus.Trading, await world.ChangeCareer(partner));
    }

    /// <summary>
    /// P9, A4, A7: the career change asks neither the stall nor the raid recruitment, nor the expert store or the street
    /// assault invitation.
    /// </summary>
    [Fact]
    public async Task P9_A4_A7_a_stall_an_expert_store_a_raid_recruitment_or_an_assault_invitation_does_not_refuse_a_career_change()
    {
        using var world = new TownWorld();
        var (stall, store, leader, member, inviter, invitee) = (world.Join(), world.Join(), world.Join(), world.Join(), world.Join(), world.Join());
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(stall));
        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(store));
        world.Recruit(leader, member);
        Assert.True(await world.InviteToAssault(inviter, invitee));

        foreach (var session in new[] { stall, store, leader, member, inviter, invitee })
            Assert.Equal(CareerChangeStatus.Unadvanced, await world.ChangeCareer(session));
    }

    // ---- P10 StreetAssaultInvitationDomainService.InviteAsync ----------------------------------------------------

    [Fact]
    public async Task P10_a_pending_invitation_on_either_side_refuses_another()
    {
        using var world = new TownWorld();
        var (inviter, invitee, third, fourth) = (world.Join(), world.Join(), world.Join(), world.Join());
        Assert.True(await world.InviteToAssault(inviter, invitee));

        Assert.False(await world.InviteToAssault(third, inviter));
        Assert.False(await world.InviteToAssault(invitee, third));
        Assert.True(await world.InviteToAssault(third, fourth));
    }

    /// <summary>P10, A1: the street assault refuses a real party on either side.</summary>
    [Fact]
    public async Task P10_A1_a_real_party_on_either_side_refuses_an_invitation()
    {
        using var world = new TownWorld();
        var (leader, member, third, fourth) = (world.Join(), world.Join(), world.Join(), world.Join());
        world.Party(leader, member);

        Assert.False(await world.InviteToAssault(third, member));
        Assert.False(await world.InviteToAssault(leader, third));
        Assert.True(await world.InviteToAssault(third, fourth));
    }

    /// <summary>P10, A2: the street assault refuses any trade on either side, accepted or not.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P10_A2_any_trade_on_either_side_refuses_an_invitation(bool accepted)
    {
        using var world = new TownWorld();
        var (trader, partner, third, fourth) = (world.Join(), world.Join(), world.Join(), world.Join());
        world.Trade(trader, partner, accepted);

        Assert.False(await world.InviteToAssault(third, trader));
        Assert.False(await world.InviteToAssault(partner, third));
        Assert.True(await world.InviteToAssault(third, fourth));
    }

    /// <summary>P10, A4, A7, A8: the street assault asks neither the stall, the expert store nor the raid recruitment.</summary>
    [Fact]
    public async Task P10_A4_A7_A8_a_stall_an_expert_store_or_a_raid_recruitment_does_not_refuse_an_invitation()
    {
        using var world = new TownWorld();
        var (stall, store, leader, member) = (world.Join(), world.Join(), world.Join(), world.Join());
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(stall));
        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(store));
        world.Recruit(leader, member);

        Assert.True(await world.InviteToAssault(stall, store));
        Assert.True(await world.InviteToAssault(leader, member));
    }

    /// <summary>
    /// P10, A8: the invitation does not ask the street assault battle; a battle refuses it all the same, because its
    /// commit takes both fighters out of town and the invitation asks for a town standing. The trade (P12) is held off a
    /// battle the same way.
    /// </summary>
    [Fact]
    public async Task P10_A8_a_battle_refuses_an_invitation_and_a_trade_only_through_the_fighters_town_standing()
    {
        using var world = new TownWorld();
        var (fighter, opponent, third) = (world.Join(), world.Join(), world.Join());
        await world.OpenBattle(fighter, opponent);
        Assert.Null(world.Standing(fighter));

        Assert.False(await world.InviteToAssault(third, fighter));
        Assert.False(await world.CanInviteToTrade(third, fighter));
    }

    // ---- P11 StreetAssaultBattleDomainService.Open --------------------------------------------------------------

    /// <summary>
    /// P11: a fighter of a battle cannot open another. A committed battle has its fighters out of town, which refuses
    /// as well; the fighter is brought back to town through the town transit, so what refuses is the battle itself.
    /// </summary>
    [Fact]
    public async Task P11_a_fighter_of_a_battle_cannot_open_another_even_standing_in_town()
    {
        using var world = new TownWorld();
        var (fighter, opponent, third, fourth) = (world.Join(), world.Join(), world.Join(), world.Join());
        await world.OpenBattle(fighter, opponent);
        Assert.Null(await world.TryOpenBattle(fighter, third));

        await world.ReturnToTown(fighter);
        Assert.NotNull(world.Standing(fighter));
        Assert.NotNull(world.Run(() => world.Get<IStreetAssaultBattleDomainService>().Find(fighter)));

        Assert.Null(await world.TryOpenBattle(fighter, third));
        Assert.Null(await world.TryOpenBattle(third, fighter));
        Assert.NotNull(await world.TryOpenBattle(third, fourth));
    }

    // ---- P12 PlayerTradeDomainService ---------------------------------------------------------------------------

    /// <summary>P12, A2: a trade on either side, accepted or not, refuses another one, at the check and at the invitation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P12_A2_any_trade_on_either_side_refuses_another(bool accepted)
    {
        using var world = new TownWorld();
        var (trader, partner, third, fourth) = (world.Join(), world.Join(), world.Join(), world.Join());
        world.Trade(trader, partner, accepted);

        Assert.False(await world.CanInviteToTrade(third, trader));
        Assert.False(await world.CanInviteToTrade(partner, third));
        Assert.Null(world.Run(() => world.Get<IPlayerTradeDomainService>().Invite(third, trader, 0)));
        Assert.True(await world.CanInviteToTrade(third, fourth));
    }

    /// <summary>
    /// P12, A4, A7, A8: the trade asks no other activity: neither the stall, the expert store, the raid recruitment nor
    /// a pending street assault invitation.
    /// </summary>
    [Fact]
    public async Task P12_A4_A7_A8_a_stall_an_expert_store_a_raid_recruitment_or_an_assault_invitation_does_not_refuse_a_trade()
    {
        using var world = new TownWorld();
        var (stall, store, leader, member, inviter, invitee) = (world.Join(), world.Join(), world.Join(), world.Join(), world.Join(), world.Join());
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(stall));
        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(store));
        world.Recruit(leader, member);
        Assert.True(await world.InviteToAssault(inviter, invitee));

        Assert.True(await world.CanInviteToTrade(stall, store));
        Assert.True(await world.CanInviteToTrade(leader, member));
        Assert.True(await world.CanInviteToTrade(inviter, invitee));
        Assert.NotNull(world.Run(() => world.Get<IPlayerTradeDomainService>().Invite(stall, store, 0)));
    }

    // ---- A6 the duel seat --------------------------------------------------------------------------------------

    /// <summary>
    /// A6: inside the transaction that seats a character (P13), the seat is visible and the character still stands in
    /// town, which is the one state that tells the points that ask the seat from those that do not: the career change
    /// (P9) and the street assault (P10) refuse it; the stall (P6), the expert store (P7), the trade (P12) and the raid
    /// recruitment (P16) let it through. Each point is shown answering otherwise before the seat in the same transaction.
    /// </summary>
    [Fact]
    public async Task P9_P10_A6_a_seat_refuses_a_career_change_and_an_assault_invitation_but_not_a_stall_an_expert_store_a_trade_or_a_raid()
    {
        using var world = new TownWorld();
        var seated = world.Join(port: TownWorld.DuelPort);
        var storeOwner = world.Join(port: TownWorld.DuelPort);
        var peer = world.Join();
        var careers = world.Get<ICareerChangeDomainService>();
        var assaults = world.Get<IStreetAssaultInvitationDomainService>();
        var trades = world.Get<IPlayerTradeDomainService>();
        var stores = world.Get<IExpertStoreGameplayDomainService>();

        await world.RolledBack(async () =>
        {
            Assert.Equal(CareerChangeStatus.Unadvanced, (await careers.ChangeAsync(seated, 1, null, DateTimeOffset.UtcNow, default)).Status);
            Assert.True(await assaults.InviteAsync(seated, peer, default));

            await world.SeatHere(seated);
            await world.SeatHere(storeOwner);
            Assert.NotNull(world.Get<ITownAreaDomainService>().Find(seated.CharacterId));

            Assert.Equal(CareerChangeStatus.WrongPlace, (await careers.ChangeAsync(seated, 1, null, DateTimeOffset.UtcNow, default)).Status);
            Assert.False(await assaults.InviteAsync(seated, peer, default));

            Assert.True(await trades.CanInviteAsync(seated, peer, default));
            Assert.Equal(ExpertStoreRejection.None, (await stores.OpenAsync(storeOwner, TownWorld.Placement, default)).Rejection);
            Assert.Equal(PrivateStoreRefusal.None, await world.OpenStallHere(seated));
            Assert.True(world.Get<IAntonRaidDomainService>().Create(TownWorld.RaidMember(seated), "raid"u8.ToArray()).Succeeded);
            return true;
        });
    }

    /// <summary>
    /// A6: once the seat is committed its holder is out of town, so the points that do not ask the seat (P6, P7, P12,
    /// P16) refuse it all the same, through the town standing they do ask; P9 and P10 refuse it on both counts.
    /// </summary>
    [Fact]
    public async Task A6_a_committed_seat_takes_its_holder_out_of_town_so_every_point_refuses_it_through_the_standing()
    {
        using var world = new TownWorld();
        var seated = world.Join(port: TownWorld.DuelPort);
        var peer = world.Join();
        await world.Commit(() => world.SeatHere(seated));
        Assert.Null(world.Standing(seated));

        Assert.Equal(CareerChangeStatus.WrongPlace, await world.ChangeCareer(seated));
        Assert.False(await world.InviteToAssault(seated, peer));
        Assert.False(await world.CanInviteToTrade(seated, peer));
        Assert.Equal(ExpertStoreRejection.InvalidState, await world.OpenExpertStore(seated));
        Assert.Equal(PrivateStoreRefusal.NotHere, await world.OpenStall(seated));
        Assert.False(world.Run(() => world.Get<IAntonRaidDomainService>().Create(TownWorld.RaidMember(seated), "raid"u8.ToArray()).Succeeded));
    }

    // ---- P15 PvpRoomDomainService.EnqueueAsync (CanQueue) --------------------------------------------------------

    /// <summary>
    /// P15, A1: the matchmaking queue refuses a real party and a seat as unavailable in the lobby; without either the
    /// same request gets past that check and stops at the channel, which here supports no matchmaking.
    /// </summary>
    [Fact]
    public async Task P15_A1_a_real_party_or_a_seat_refuses_the_matchmaking_queue_as_unavailable_in_lobby()
    {
        using var world = new TownWorld();
        var (alone, leader, member) = (world.Join(port: TownWorld.DuelPort), world.Join(), world.Join(port: TownWorld.DuelPort));
        world.Party(leader, member);
        var queue = world.Get<IPvpMatchmakingDomainService>();
        Task<PvpMatchmakingDecision> Enqueue(SelectedSessionIdentity session) => world.RolledBack(async () =>
            (await queue.EnqueueAsync(session, PvpBattleMode.Individual, ImmutableArray<Dfo.Server.Data.Characters.CharacterCareer>.Empty, default)).Decision);

        Assert.Equal(PvpMatchmakingDecision.ChannelUnavailable, await Enqueue(alone));
        Assert.Equal(PvpMatchmakingDecision.UnavailableInLobby, await Enqueue(member));
        Assert.Equal(PvpMatchmakingDecision.UnavailableInLobby, await world.RolledBack(async () =>
        {
            await world.SeatHere(alone);
            return (await queue.EnqueueAsync(alone, PvpBattleMode.Individual, ImmutableArray<Dfo.Server.Data.Characters.CharacterCareer>.Empty, default)).Decision;
        }));
    }

    // ---- P16 AntonRaidDomainService -----------------------------------------------------------------------------

    /// <summary>P16: a member of a raid recruitment, leader or not, cannot apply to another one.</summary>
    [Fact]
    public void P16_a_member_of_a_raid_recruitment_cannot_apply_to_another()
    {
        using var world = new TownWorld();
        var (leader, otherLeader, otherMember, applicant) = (world.Join(), world.Join(), world.Join(), world.Join());
        var raid = world.Recruit(leader);
        world.Recruit(otherLeader, otherMember);
        var raids = world.Get<IAntonRaidDomainService>();

        world.Run(() =>
        {
            Assert.Equal(raid, raids.CheckApplicantTarget(applicant, leader));
            Assert.Null(raids.CheckApplicantTarget(otherMember, leader));
            Assert.Null(raids.CheckApplicantTarget(otherLeader, leader));
            Assert.Null(raids.Request(TownWorld.RaidMember(otherMember), TownWorld.RaidMember(leader)));
            Assert.NotNull(raids.Request(TownWorld.RaidMember(applicant), TownWorld.RaidMember(leader)));
            return true;
        });
    }

    /// <summary>P16, A1: the raid recruitment does not refuse a real party; the leader and an approved applicant leave theirs.</summary>
    [Fact]
    public void P16_A1_a_real_party_does_not_refuse_a_raid_recruitment_and_is_left_on_joining()
    {
        using var world = new TownWorld();
        var (leader, leaderPartner, applicant, applicantPartner) = (world.Join(), world.Join(), world.Join(), world.Join());
        world.Party(leaderPartner, leader);
        world.Party(applicantPartner, applicant);

        world.Recruit(leader, applicant);

        Assert.False(world.InRealParty(leader));
        Assert.False(world.InRealParty(applicant));
    }

    // ---- P17 GuildPartyTeleportDomainService.PrepareAsync --------------------------------------------------------

    /// <summary>
    /// P17, A1: the guild party teleport requires a real party led by the caller, and asks no activity: a party whose
    /// leader keeps a stall and whose member keeps an expert store and an accepted trade is prepared exactly as one
    /// without any of these. The expert store is opened before its owner joins the party, since the opening refuses a
    /// real party (P7).
    /// </summary>
    [Fact]
    public async Task P17_A1_the_party_teleport_requires_a_real_party_and_asks_no_activity()
    {
        using var world = new TownWorld();
        var (alone, plainLeader, plainMember) = (world.Join(), world.Join(), world.Join());
        var (leader, member, outsider) = (world.Join(), world.Join(), world.Join());
        var teleports = world.Get<IGuildPartyTeleportDomainService>();
        var target = new GuildPartyTeleportTarget(TownWorld.RaidTown, 0, 300, 300, 0);
        Task<GuildPartyTeleportPreparation> Prepare(SelectedSessionIdentity caller) => world.Run(async () => await teleports.PrepareAsync(caller, target, default));

        Assert.Equal(GuildPartyTeleportRefusal.PartyLeaderRequired, (await Prepare(alone)).Refusal);
        world.Party(plainLeader, plainMember);
        Assert.Equal(GuildPartyTeleportRefusal.PartyLeaderRequired, (await Prepare(plainMember)).Refusal);
        var plain = await Prepare(plainLeader);
        // Past the party and together checks, the test town offers no destination: the answer every member state is compared with.
        Assert.Equal(GuildPartyTeleportRefusal.DestinationUnavailable, plain.Refusal);

        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(member));
        world.Party(leader, member);
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(leader));
        world.Trade(member, outsider, accepted: true);

        var busy = await Prepare(leader);
        Assert.Equal(plain.Refusal, busy.Refusal);
        Assert.Equal(plain.Plan?.Destination, busy.Plan?.Destination);
    }
}
