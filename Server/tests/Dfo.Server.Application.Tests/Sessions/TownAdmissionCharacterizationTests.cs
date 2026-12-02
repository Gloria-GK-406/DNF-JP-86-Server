using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.ExpertJobs;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Data.World;
using TownWorld = Dfo.Server.Application.Tests.Sessions.TownAdmissionCharacterizationWorld;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// Characterization of the town and social admission points (spec-005 TASK-02): each test pins today's refusal, or
/// today's lack of one, at one judgement point named by its P number in the spec-005 admission recheck, and the
/// asymmetry it carries, numbered as in the recheck's section 4: A1 the real party asked one way or the other, A2 the
/// trade asked whole or only once accepted, A3 the expert store asked by character or by session, A4 the stall asked
/// by the expert store alone, A6 the duel seat asked by some points only, A7 the raid recruitment asked by none of
/// these, A8 the street assault invitation asking more than it is asked.
/// </summary>
/// <remarks>
/// Each refusal is shown against a control on the same input without the occupancy, so the occupancy is what changes
/// the answer; each "not asked" is shown as the same answer as that control. The points assert refusals only, never
/// frames. Already pinned elsewhere and not repeated: P13 (PvpRoomDomainServiceTests.
/// Creating_is_refused_for_a_bad_map_or_password_a_party_member_or_a_seated_character, Entry_is_refused_without_changing_anything_when_full_not_waiting_already_seated_or_in_a_party,
/// An_accepted_invitation_enters_the_room -- the duel channel, the seat and the real party, A1); P14 (PvpRoomDomainServiceTests.
/// Inviting_is_refused_for_a_target_in_a_party_seated_outside_the_lobby_or_blacklisted -- seat, real party, lobby, A1);
/// P16 channel, capacity and rejoin (AntonRaidRecruitmentTests). P8 asks only the town standing of visitor and owner and
/// P18 no occupancy, so neither has a case here.
/// </remarks>
public sealed partial class TownAdmissionCharacterizationTests
{
    // ---- P6 PrivateStoreDomainService.OpenAsync ------------------------------------------------------------------

    [Fact]
    public async Task P6_an_expert_store_of_the_session_refuses_a_stall_as_already_open()
    {
        using var world = new TownWorld();
        var owner = world.Join();
        world.HoldExpertStore(owner);

        Assert.Equal(PrivateStoreRefusal.AlreadyOpen, await world.OpenStall(owner));
    }

    /// <summary>P6, A3: the stall asks the expert store by session, so a store held under another session of the character does not refuse it.</summary>
    [Fact]
    public async Task P6_A3_an_expert_store_held_under_another_session_of_the_character_does_not_refuse_a_stall()
    {
        using var world = new TownWorld();
        var owner = world.Join();
        world.HoldExpertStore(TownWorld.AnotherSessionOf(owner));
        Assert.True(world.Run(() => world.Get<IExpertStoreDomainService>().HasOpenStore(owner.CharacterId)));

        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(owner));
    }

    [Fact]
    public async Task P6_an_open_stall_refuses_a_second_one_as_already_open()
    {
        using var world = new TownWorld();
        var owner = world.Join();
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(owner));

        Assert.Equal(PrivateStoreRefusal.AlreadyOpen, await world.OpenStall(owner));
    }

    /// <summary>P6, A1: the stall does not ask the party; a member of a real party opens one.</summary>
    [Fact]
    public async Task P6_A1_a_real_party_does_not_refuse_a_stall()
    {
        using var world = new TownWorld();
        var owner = world.Join();
        world.Party(world.Join(), owner);
        Assert.True(world.InRealParty(owner));

        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(owner));
    }

    // ---- P7 ExpertStoreGameplayDomainService.OpenAsync ----------------------------------------------------------

    /// <summary>P7, A1: the expert store refuses a member of a real party; alone, the same opening succeeds.</summary>
    [Fact]
    public async Task P7_A1_a_real_party_refuses_an_expert_store_as_invalid_state()
    {
        using var world = new TownWorld();
        var alone = world.Join();
        var member = world.Join();
        world.Party(world.Join(), member);

        Assert.Equal(ExpertStoreRejection.None, await world.OpenExpertStore(alone));
        Assert.Equal(ExpertStoreRejection.InvalidState, await world.OpenExpertStore(member));
    }

    /// <summary>P7, A4: the expert store is the one point that asks the stall.</summary>
    [Fact]
    public async Task P7_A4_an_open_stall_refuses_an_expert_store_as_invalid_state()
    {
        using var world = new TownWorld();
        var owner = world.Join();
        Assert.Equal(PrivateStoreRefusal.None, await world.OpenStall(owner));

        Assert.Equal(ExpertStoreRejection.InvalidState, await world.OpenExpertStore(owner));
    }

    /// <summary>
    /// P7, A3: the expert store asks itself by character, so a store held under another session of the character
    /// refuses as the session's own store does.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P7_A3_an_expert_store_of_the_character_refuses_another_as_invalid_state(bool underAnotherSession)
    {
        using var world = new TownWorld();
        var owner = world.Join();
        world.HoldExpertStore(underAnotherSession ? TownWorld.AnotherSessionOf(owner) : owner);

        Assert.Equal(ExpertStoreRejection.InvalidState, await world.OpenExpertStore(owner));
    }

    // ---- P21 EnchanterStoreOperations.RepairAsync, DisjointerOperations.MaintainAsync -----------------------------

    /// <summary>
    /// P21, A3: machine maintenance asks the expert store by session: the session's own open store refuses it, a store
    /// held under another session of the character does not (the repair goes through as without any store).
    /// </summary>
    [Theory]
    [InlineData(ExpertJobType.Disjointer)]
    [InlineData(ExpertJobType.Enchanter)]
    public async Task P21_A3_only_the_sessions_own_expert_store_refuses_machine_maintenance(ExpertJobType job)
    {
        using var world = new TownWorld();
        var owner = world.Join(job);
        var other = world.Join(job);
        Assert.Equal(ExpertMachineMaintenanceRejection.None, await Repair(world, owner));

        world.HoldExpertStore(owner);
        world.HoldExpertStore(TownWorld.AnotherSessionOf(other));

        Assert.Equal(ExpertMachineMaintenanceRejection.InvalidState, await Repair(world, owner));
        Assert.Equal(ExpertMachineMaintenanceRejection.None, await Repair(world, other));
    }

    /// <summary>The repair command of the character's machine, rolled back.</summary>
    private static Task<ExpertMachineMaintenanceRejection> Repair(TownWorld world, SelectedSessionIdentity owner) =>
        world.RolledBack(async () =>
        {
            var job = world.Get<IExpertJobDomainService>().Get(owner.CharacterId);
            return (await TestEffectFootprints.Run(owner, async footprint =>
                await job.GetDisjointerAsync(default) is { } disjointer
                    ? await disjointer.RepairAsync(owner, footprint, default)
                    : await (await job.GetEnchanterAsync(default))!.RepairAsync(owner, footprint, default))).Rejection;
        });
}
