using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.AccountStriker;
using Dfo.Server.Protocol.Game.GuildVolunteers;
using Dfo.Server.Protocol.Game.InventorySort;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.RecoverStamina;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.UseStackable;
using World = Dfo.Server.Protocol.Tests.Game.Admission.ProtocolAdmissionCharacterizationServer;

namespace Dfo.Server.Protocol.Tests.Game.Admission;

/// <summary>
/// Characterization of the single-player commands' admission points that the protocol commands judge themselves
/// (spec-005 TASK-03), driven from the client frame and named by their Q number in the spec-005 admission recheck
/// (section 2.2): Q11 weakness recovery, Q12 guild volunteer mutations, Q13 cargo sort, Q14 account striker selection
/// and Q15 using a stackable item in a practice room. Asymmetries are numbered as in the recheck's section 4: A5 "in a
/// dungeon" asked as the participation alone, A6 the duel seat asked by the party commands but not here, A7 the raid
/// recruitment likewise, A9 these judgements living in the protocol commands.
/// </summary>
/// <remarks>
/// <para>
/// The participation is always a bare one (<see cref="Dfo.Server.Abstractions.World.IDungeonParticipationDomainService.TryClaim"/>,
/// ordinary mode, no run and no tower seat), so a refusal shows the point asks the participation and nothing else.
/// Each refusal is followed by the same request after the participation is released, which is answered otherwise.
/// </para>
/// <para>
/// Already pinned elsewhere and not repeated: Q11 for a tower seat (Application WeaknessGoldRecoveryTests); Q12 for
/// tower participations through a stand-in registry (AccountStrikerSkillInfoFlowTests.Tower_occupancy_blocks_guild_volunteer_mutations);
/// Q13 for a tower seat (Application WarehouseStorageTests); Q15's practice room end to end (Networking PvpDuelWireTests).
/// </para>
/// </remarks>
public sealed class PlayerCommandAdmissionCharacterizationTests
{
    private const ushort RecoverStamina = 0x0009;
    private const ushort RequestPeer = 0x000A;
    private const ushort SortItem = 0x0014;
    private const ushort UseStackable = 0x002C;
    private const ushort StrikerSelect = 0x01E8;
    private const ushort GuildBuyContent = 0x02F8;
    private const ushort VolunteerRegister = 0x02FE;
    private const ushort VolunteerRemove = 0x02FF;
    private const ushort VolunteerRent = 0x0300;
    private const ushort VolunteerCancel = 0x0301;

    /// <summary>RECOVER_STAMINA paying gold; a character already at full weakness is answered 18.</summary>
    private static readonly byte[] GoldRecovery = [0, 0];
    private const byte AlreadyFull = 18;
    private const byte RecoveryRefused = 4;

    /// <summary>ACCOUNT_STRIKER_SELECT roster position 0: clearing the selection, which needs no striker content.</summary>
    private static readonly byte[] ClearStriker = [0, 0, 0];

    /// <summary>USE_STACKABLE for item 10000 in bag slot 9, which holds nothing.</summary>
    private static readonly byte[] UseEmptySlot = [9, 0, 0, 0, 0, 0, 0, 0x10, 0x27, 0, 0];

    // ---- Q11 RecoverStaminaSlice ------------------------------------------------------------------------------------

    /// <summary>Q11, A5: a participation refuses weakness recovery with code 4; released, the same request is answered 18 (already full).</summary>
    [Fact]
    public async Task Q11_A5_a_participation_refuses_weakness_recovery_with_code_4()
    {
        await using var world = new World();
        var character = world.Join();
        var owner = await world.Claim(character);

        Assert.Equal(RecoveryRefused, (await world.SendAsync(character, RecoverStamina, GoldRecovery)).Single<RecoverStaminaResponse>().ErrorCode);

        await world.Release(character, owner);
        Assert.Equal(AlreadyFull, (await world.SendAsync(character, RecoverStamina, GoldRecovery)).Single<RecoverStaminaResponse>().ErrorCode);
    }

    // ---- Q12 GameGuildVolunteerCommandHandler -----------------------------------------------------------------------

    /// <summary>
    /// Q12, A5: a participation refuses each guild volunteer mutation (register, rent, cancel, remove) with 0x22 and
    /// leaves it undone; each is then made by the same request once the participation is released.
    /// </summary>
    [Fact]
    public async Task Q12_A5_a_participation_refuses_every_guild_volunteer_mutation_with_0x22()
    {
        await using var world = new World(World.GuildVolunteerContent);
        var leader = world.Join();
        var volunteer = world.Join();
        world.Sql($"""
            UPDATE characters SET level=80 WHERE character_id IN ({leader.CharacterId.Value},{volunteer.CharacterId.Value});
            UPDATE characters SET job=4, grow_type=17 WHERE character_id={volunteer.CharacterId.Value};
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level) VALUES({volunteer.CharacterId.Value},'pve',0,3,44,5);
            INSERT INTO guilds(guild_id,name,name_key,promotion,gm_points,created_at) VALUES(1,'fixture','fixture','',10000,0);
            INSERT INTO guild_members(guild_id,character_id,is_leader,joined_at) VALUES(1,{leader.CharacterId.Value},1,0),(1,{volunteer.CharacterId.Value},0,0);
            """);
        Assert.DoesNotContain((await world.SendAsync(leader, GuildBuyContent, 4, 0, 0, 0)).Reply, message => message is GuildVolunteerReply);
        byte[] rent = [(byte)volunteer.CharacterId.Value, 0, 0, 0, 44, 0, 0, 0];

        await RefusedThenMade(volunteer, VolunteerRegister, []);
        await RefusedThenMade(leader, VolunteerRent, rent);
        await RefusedThenMade(leader, VolunteerCancel, []);
        await RefusedThenMade(volunteer, VolunteerRemove, [0, 0, 0, 0]);

        async Task RefusedThenMade(SelectedSessionIdentity actor, ushort type, byte[] body)
        {
            var owner = await world.Claim(actor);
            Assert.Equal([0, 0x22], (await world.SendAsync(actor, type, body)).Single<GuildVolunteerReply>().Body);
            await world.Release(actor, owner);
            Assert.Equal(1, (await world.SendAsync(actor, type, body)).Single<GuildVolunteerReply>().Body[0]);
        }
    }

    // ---- Q13 GameSortItemCommandHandler -----------------------------------------------------------------------------

    /// <summary>
    /// Q13, A5: a participation refuses sorting either cargo (no result: <c>00 01 list</c>) and does not touch sorting
    /// what is carried; released, the cargo sorts.
    /// </summary>
    [Theory]
    [InlineData(2, 11)]
    [InlineData(12, 0)]
    public async Task Q13_A5_a_participation_refuses_sorting_a_cargo_but_not_the_bag(byte list, byte category)
    {
        await using var world = new World();
        var character = world.Join();
        world.Sql($"INSERT INTO account_cargo_state(account_id,selection_key,value32) VALUES({character.AccountId.Value},1,0)");
        world.BindInventory(character);
        var owner = await world.Claim(character);

        Assert.Equal(new SortItemResponse(list, false, 1), (await world.SendAsync(character, SortItem, list, category, 0)).Single<SortItemResponse>());
        Assert.Equal(new SortItemResponse(0, true), (await world.SendAsync(character, SortItem, 0, 2, 0)).Single<SortItemResponse>());

        await world.Release(character, owner);
        Assert.Equal(new SortItemResponse(list, true), (await world.SendAsync(character, SortItem, list, category, 0)).Single<SortItemResponse>());
    }

    // ---- Q14 GameAccountStrikerSelectCommandHandler -----------------------------------------------------------------

    /// <summary>Q14, A5: a participation refuses selecting an account striker (the bare refusal envelope); released, the same request is answered with the striker state.</summary>
    [Fact]
    public async Task Q14_A5_a_participation_refuses_selecting_an_account_striker()
    {
        await using var world = new World();
        var character = world.Join();
        var owner = await world.Claim(character);

        var refused = await world.SendAsync(character, StrikerSelect, ClearStriker);
        Assert.IsType<AccountStrikerSelectRefusal>(Assert.Single(refused.Reply));

        await world.Release(character, owner);
        Assert.IsType<SupportCharacterStateMessage>(Assert.Single((await world.SendAsync(character, StrikerSelect, ClearStriker)).Reply));
    }

    // ---- Q15 GameUseStackableCommandHandler -------------------------------------------------------------------------

    /// <summary>
    /// Q15: a practice room seat refuses using a stackable item as not usable here (code 19, <c>PlaceNotAllowed</c>)
    /// before the slot is even looked at; a seat in an ordinary duel room is not refused for it and gets the empty
    /// slot's silent refusal (code 2), as a character in town does.
    /// </summary>
    [Theory]
    [InlineData(PvpBattleMode.Practice, UseStackableResponse.CurrentlyUnusable)]
    [InlineData(PvpBattleMode.Individual, UseStackableResponse.Silent)]
    public async Task Q15_only_a_practice_room_seat_refuses_using_a_stackable_item(PvpBattleMode mode, byte code)
    {
        await using var world = new World();
        var seated = world.Join(World.DuelPort);
        var room = await world.Seat(seated, mode);
        Assert.Equal(mode == PvpBattleMode.Practice, room.IsPractice);
        var standing = world.Join(World.DuelPort);

        Assert.Equal(code, (await world.SendAsync(seated, UseStackable, UseEmptySlot)).Single<UseStackableResponse>().ErrorCode);
        Assert.Equal(UseStackableResponse.Silent,
            (await world.SendAsync(standing, UseStackable, UseEmptySlot)).Single<UseStackableResponse>().ErrorCode);
    }

    // ---- A6 / A7: what the party commands ask, these do not ---------------------------------------------------------

    public enum Occupancy { Seat, RaidRecruitment }

    /// <summary>
    /// A6, A7: a duel seat and a raid recruitment membership refuse the party invitation (Q1, Q3: 0x13), but none of
    /// Q11, Q13, Q14 asks them: weakness recovery, cargo sort and striker selection answer exactly as without them.
    /// </summary>
    [Theory]
    [InlineData(Occupancy.Seat)]
    [InlineData(Occupancy.RaidRecruitment)]
    public async Task A6_A7_a_seat_or_a_raid_recruitment_refuses_a_party_but_not_recovery_sort_or_striker(Occupancy occupancy)
    {
        await using var world = new World();
        var port = occupancy == Occupancy.Seat ? World.DuelPort : World.GeneralPort;
        var character = world.Join(port);
        var inviter = world.Join(port);
        world.BindInventory(character);
        if (occupancy == Occupancy.Seat)
            Assert.NotNull((await world.Seat(character)).Owner);
        else
            world.Recruit(world.Join(), character);
        Assert.Null(world.Participation(character));

        Assert.Equal(new RequestPeerRefusal(0x13, 0), Assert.Single((await world.SendAsync(inviter, RequestPeer,
            (byte)character.WireUserId, (byte)(character.WireUserId >> 8), 0, 0, 0, 0, 0)).Reply));
        Assert.Equal(AlreadyFull, (await world.SendAsync(character, RecoverStamina, GoldRecovery)).Single<RecoverStaminaResponse>().ErrorCode);
        Assert.Equal(new SortItemResponse(2, true), (await world.SendAsync(character, SortItem, 2, 11, 0)).Single<SortItemResponse>());
        Assert.IsType<SupportCharacterStateMessage>(Assert.Single((await world.SendAsync(character, StrikerSelect, ClearStriker)).Reply));
    }
}
