using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using World = Dfo.Server.Protocol.Tests.Game.Admission.ProtocolAdmissionCharacterizationServer;

namespace Dfo.Server.Protocol.Tests.Game.Admission;

/// <summary>
/// Characterization of the party commands' admission points (spec-005 TASK-03), driven from the client frame: each
/// test pins today's refusal, or today's lack of one, at a judgement point named by its Q number in the spec-005
/// admission recheck (section 2.2), and the asymmetry it carries, numbered as in the recheck's section 4: A5 "in a
/// dungeon" spelt as the run (Q4) or as the participation (Q8), A6 the duel seat asked by the party commands, A7 the
/// raid recruitment asked only by the party commands, A9 these judgements living in the protocol commands.
/// </summary>
/// <remarks>
/// <para>
/// Each refusal is shown against a control on the same input without the occupancy, so the occupancy is what changes
/// the answer. The answers are what the client reads: the refusal message and its code (0x13 refused, 0x08 town only,
/// 0x12 not in a party), and the party and run left as they were. On the acceptance side every reason here maps to
/// 0x13, so which judgement refused is not visible there; the order of the judgements is pinned on the invitation
/// side, where the town and run refusals answer 0x08.
/// </para>
/// <para>
/// Already pinned elsewhere and not repeated: Q1 PvpRoomInviteTests.A_party_invitation_from_or_to_a_seated_character_is_refused,
/// Q1/Q15 PvpDuelWireTests (Networking); Q8 for a tower seat DungeonOwnerRoutingCharacterizationTests.Party
/// (Removing_a_member_seated_in_a_tower_is_refused_before_any_tower_work). PartyCommandHandlerTests.RunningParty
/// covers Q3–Q6 through a hand-built handler whose construction fails at the spec-005 baseline.
/// </para>
/// </remarks>
public sealed class PartyAdmissionCharacterizationTests
{
    private const ushort RequestPeer = 0x000A;
    private const ushort ResponsePeer = 0x000B;
    private const ushort SetPartyInfo = 0x000C;
    private const ushort LeaveParty = 0x000D;
    private const ushort RemovePartyMember = 0x000E;
    private const ushort ChangePartyLeader = 0x0079;

    private const byte Refused = 0x13;
    private const byte TownOnly = 0x08;

    public enum Side { Inviter, Invitee }

    /// <summary>REQUEST_PEER / RESPONSE_PEER type 0 naming the other side by its wire user id.</summary>
    private static byte[] Peer(SelectedSessionIdentity other) => [(byte)other.WireUserId, (byte)(other.WireUserId >> 8), 0, 0, 0, 0, 0];

    private static readonly byte[] Settings = [0, 0, 4, 0, 0, 0, 0, 5, 0, 2, 0xFF, 0xFF];

    /// <summary>An invitation the party commands let through: nothing back to the inviter, the invitation to the invitee.</summary>
    private static void AssertInvited(World.Sent sent, SelectedSessionIdentity invitee)
    {
        Assert.Empty(sent.Reply);
        Assert.NotEmpty(sent.To(invitee));
    }

    private static void AssertInviteRefused(World.Sent sent, SelectedSessionIdentity invitee, byte code)
    {
        Assert.Equal(new RequestPeerRefusal(code, 0), Assert.Single(sent.Reply));
        Assert.Empty(sent.To(invitee));
    }

    // ---- Q1 / Q5: the duel seat (A6) --------------------------------------------------------------------------------

    /// <summary>Q1, A6: a seat on either side refuses the invitation 0x13; both on the duel listener in the control too.</summary>
    [Theory]
    [InlineData(Side.Inviter, true)]
    [InlineData(Side.Invitee, true)]
    [InlineData(Side.Inviter, false)]
    public async Task Q1_A6_a_seat_on_either_side_refuses_a_party_invitation(Side seated, bool seat)
    {
        await using var world = new World();
        var inviter = world.Join(World.DuelPort);
        var invitee = world.Join(World.DuelPort);
        if (seat) await world.Seat(seated == Side.Inviter ? inviter : invitee);

        var sent = await world.SendAsync(inviter, RequestPeer, Peer(invitee));

        if (seat) AssertInviteRefused(sent, invitee, Refused);
        else AssertInvited(sent, invitee);
    }

    /// <summary>Q5, A6: a seat on either side refuses accepting a pending invitation 0x13 and forms no party.</summary>
    [Theory]
    [InlineData(Side.Inviter, true)]
    [InlineData(Side.Invitee, true)]
    [InlineData(Side.Inviter, false)]
    public async Task Q5_A6_a_seat_on_either_side_refuses_accepting_a_party_invitation(Side seated, bool seat)
    {
        await using var world = new World();
        var inviter = world.Join(World.DuelPort);
        var invitee = world.Join(World.DuelPort);
        world.PartyInvitation(inviter, invitee);
        if (seat) await world.Seat(seated == Side.Inviter ? inviter : invitee);

        var sent = await world.SendAsync(invitee, ResponsePeer, Peer(inviter));

        if (seat)
        {
            Assert.Equal(new ResponsePeerRefusal(Refused, 0), Assert.Single(sent.Reply));
            Assert.Empty(world.PartyMembers(inviter));
            Assert.Empty(world.PartyMembers(invitee));
        }
        else
        {
            Assert.DoesNotContain(sent.Reply, message => message is ResponsePeerRefusal);
            Assert.Equal([inviter.CharacterId, invitee.CharacterId], world.PartyMembers(inviter));
        }
    }

    /// <summary>
    /// Q1 before Q2 and Q4 (A9): the seat is judged first. A seated character has left town and here also holds a run,
    /// yet the answer is the seat's 0x13; the same character out of town with the same run and no seat answers 0x08.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Q1_the_seat_is_judged_before_the_town_standing_and_the_run(bool seat)
    {
        await using var world = new World();
        var inviter = world.Join(World.DuelPort);
        var invitee = world.Join(World.DuelPort);
        if (seat) await world.Seat(invitee);
        else await world.LeaveTown(invitee);
        await world.BeginRun(invitee);
        Assert.Null(world.Standing(invitee));

        AssertInviteRefused(await world.SendAsync(inviter, RequestPeer, Peer(invitee)), invitee, seat ? Refused : TownOnly);
    }

    // ---- Q3 / Q5 / Q6 / Q7: the raid recruitment (A7) ---------------------------------------------------------------

    public enum RaidSide { None, Inviter, Invitee, Both }

    /// <summary>
    /// Q3, A7: a recruitment member on either side refuses the invitation 0x13. Both sides members turns the invitation
    /// into a squad invitation, which a recruitment still in its recruiting stage refuses with the same 0x13, so the
    /// turn is not visible from the client here.
    /// </summary>
    [Theory]
    [InlineData(RaidSide.Inviter)]
    [InlineData(RaidSide.Invitee)]
    [InlineData(RaidSide.Both)]
    [InlineData(RaidSide.None)]
    public async Task Q3_A7_a_raid_recruitment_member_on_either_side_refuses_a_party_invitation(RaidSide member)
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        Recruit(world, member, inviter, invitee);

        var sent = await world.SendAsync(inviter, RequestPeer, Peer(invitee));

        if (member == RaidSide.None) AssertInvited(sent, invitee);
        else AssertInviteRefused(sent, invitee, Refused);
    }

    /// <summary>Q5, A7: a recruitment member on either side refuses accepting a pending invitation 0x13 and forms no party.</summary>
    [Theory]
    [InlineData(RaidSide.Inviter)]
    [InlineData(RaidSide.Invitee)]
    [InlineData(RaidSide.None)]
    public async Task Q5_A7_a_raid_recruitment_member_on_either_side_refuses_accepting_a_party_invitation(RaidSide member)
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        world.PartyInvitation(inviter, invitee);
        Recruit(world, member, inviter, invitee);

        var sent = await world.SendAsync(invitee, ResponsePeer, Peer(inviter));

        if (member == RaidSide.None)
        {
            Assert.DoesNotContain(sent.Reply, message => message is ResponsePeerRefusal);
            Assert.Equal([inviter.CharacterId, invitee.CharacterId], world.PartyMembers(inviter));
        }
        else
        {
            Assert.Equal(new ResponsePeerRefusal(Refused, 0), Assert.Single(sent.Reply));
            Assert.Empty(world.PartyMembers(inviter));
            Assert.Empty(world.PartyMembers(invitee));
        }
    }

    /// <summary>Q3 before Q4 (A9): a recruitment member who also holds a run in town answers the recruitment's 0x13, not the run's 0x08.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Q3_the_raid_recruitment_is_judged_before_the_run(bool member)
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        if (member) Recruit(world, RaidSide.Invitee, inviter, invitee);
        await world.BeginRun(invitee);

        AssertInviteRefused(await world.SendAsync(inviter, RequestPeer, Peer(invitee)), invitee, member ? Refused : TownOnly);
    }

    /// <summary>Q6, A7: a recruitment member cannot set ordinary party information (0x13, no party); the same character otherwise opens a party.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Q6_A7_a_raid_recruitment_member_cannot_set_party_information(bool member)
    {
        await using var world = new World();
        var character = world.Join();
        if (member) world.Recruit(world.Join(), character);

        var sent = await world.SendAsync(character, SetPartyInfo, Settings);

        if (member)
        {
            Assert.Equal(new SetPartyInfoRefusal(Refused), Assert.Single(sent.Reply));
            Assert.Empty(world.PartyMembers(character));
        }
        else
        {
            Assert.DoesNotContain(sent.Reply, message => message is SetPartyInfoRefusal);
            Assert.Equal([character.CharacterId], world.PartyMembers(character));
        }
    }

    public enum PartyCommand { Leave, Remove, ChangeLeader }

    /// <summary>
    /// Q7, A7: a recruitment member's leave, removal and leader change are refused 0x13 and leave the party as it was.
    /// </summary>
    /// <remarks>
    /// The party is formed through the party owner after the member joined the recruitment: through the protocol Q3
    /// refuses forming it, so only the owner's own write reaches the state in which Q7 alone decides. The control is the
    /// same party with no recruitment.
    /// </remarks>
    [Theory]
    [InlineData(PartyCommand.Leave, true)]
    [InlineData(PartyCommand.Remove, true)]
    [InlineData(PartyCommand.ChangeLeader, true)]
    [InlineData(PartyCommand.Leave, false)]
    [InlineData(PartyCommand.Remove, false)]
    [InlineData(PartyCommand.ChangeLeader, false)]
    public async Task Q7_A7_a_raid_recruitment_member_cannot_leave_remove_or_hand_over_a_party(PartyCommand command, bool member)
    {
        await using var world = new World();
        var leader = world.Join();
        var other = world.Join();
        if (member) world.Recruit(world.Join(), leader);
        world.Party(leader, other);

        var sent = command switch
        {
            PartyCommand.Leave => await world.SendAsync(leader, LeaveParty),
            PartyCommand.Remove => await world.SendAsync(leader, RemovePartyMember, 1),
            _ => await world.SendAsync(leader, ChangePartyLeader, 1),
        };

        if (member)
        {
            Assert.Equal(command switch
            {
                PartyCommand.Leave => new LeavePartyRefusal(Refused),
                PartyCommand.Remove => new RemovePartyMemberRefusal(Refused),
                _ => (IServerNetworkMessage)new ChangePartyLeaderRefusal(Refused),
            }, Assert.Single(sent.Reply));
            Assert.Equal([leader.CharacterId, other.CharacterId], world.PartyMembers(leader));
            Assert.Equal(leader.CharacterId, world.PartyLeader(leader));
            return;
        }
        switch (command)
        {
            case PartyCommand.Leave:
                Assert.Empty(world.PartyMembers(leader));
                break;
            case PartyCommand.Remove:
                Assert.Equal([leader.CharacterId], world.PartyMembers(leader));
                break;
            default:
                Assert.Equal(other.CharacterId, world.PartyLeader(leader));
                break;
        }
    }

    // ---- Q4 / Q5: the run (A5) --------------------------------------------------------------------------------------

    /// <summary>
    /// Q4, A5: a run on either side refuses the invitation as "not standing in town" (0x08). Entering a run leaves town
    /// only at the town transit's later step, so these characters still stand in town and reach the run guard; in the
    /// game the town check (Q2) refuses first with the same code.
    /// </summary>
    [Theory]
    [InlineData(Side.Inviter, true)]
    [InlineData(Side.Invitee, true)]
    [InlineData(Side.Inviter, false)]
    public async Task Q4_A5_a_run_on_either_side_refuses_a_party_invitation_as_not_in_town(Side running, bool run)
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        if (run) await world.BeginRun(running == Side.Inviter ? inviter : invitee);
        Assert.NotNull(world.Standing(inviter));
        Assert.NotNull(world.Standing(invitee));

        var sent = await world.SendAsync(inviter, RequestPeer, Peer(invitee));

        if (run) AssertInviteRefused(sent, invitee, TownOnly);
        else AssertInvited(sent, invitee);
    }

    /// <summary>Q4, A5: the guard asks the run, not the participation: a participation with no run behind it does not refuse the invitation.</summary>
    [Fact]
    public async Task Q4_A5_a_participation_without_a_run_does_not_refuse_a_party_invitation()
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        await world.Claim(invitee);
        Assert.Null(world.RunOf(invitee));

        AssertInvited(await world.SendAsync(inviter, RequestPeer, Peer(invitee)), invitee);
    }

    /// <summary>Q5, A5: a run on either side refuses accepting a pending invitation (0x13) and leaves party and run as they were.</summary>
    [Theory]
    [InlineData(Side.Inviter, true)]
    [InlineData(Side.Invitee, true)]
    [InlineData(Side.Inviter, false)]
    public async Task Q5_A5_a_run_on_either_side_refuses_accepting_a_party_invitation(Side running, bool run)
    {
        await using var world = new World();
        var inviter = world.Join();
        var invitee = world.Join();
        world.PartyInvitation(inviter, invitee);
        var runner = running == Side.Inviter ? inviter : invitee;
        var held = run ? await world.BeginRun(runner) : null;

        var sent = await world.SendAsync(invitee, ResponsePeer, Peer(inviter));

        if (run)
        {
            Assert.Equal(new ResponsePeerRefusal(Refused, 0), Assert.Single(sent.Reply));
            Assert.Empty(world.PartyMembers(inviter));
            Assert.Empty(world.PartyMembers(invitee));
            Assert.Equal(held!.RunId, world.RunOf(runner)?.RunId);
            Assert.Equal([runner.CharacterId], world.RunOf(runner)!.Participants.Select(participant => participant.CharacterId));
        }
        else
        {
            Assert.DoesNotContain(sent.Reply, message => message is ResponsePeerRefusal);
            Assert.Equal([inviter.CharacterId, invitee.CharacterId], world.PartyMembers(inviter));
        }
    }

    // ---- Q8: removal while any candidate is in a dungeon (A5) -------------------------------------------------------

    public enum Holder { None, Caller, Target, OtherMember }

    /// <summary>
    /// Q8, A5: a participation held by the caller, the target or any other online member refuses removing a member
    /// (0x13) and leaves the party whole. It asks the participation alone: none of these holds a run or a tower seat.
    /// </summary>
    [Theory]
    [InlineData(Holder.Caller)]
    [InlineData(Holder.Target)]
    [InlineData(Holder.OtherMember)]
    [InlineData(Holder.None)]
    public async Task Q8_A5_a_participation_of_any_candidate_refuses_removing_a_member(Holder holder)
    {
        await using var world = new World();
        var leader = world.Join();
        var target = world.Join();
        var other = world.Join();
        world.Party(leader, target, other);
        if (holder != Holder.None)
        {
            var holding = holder switch { Holder.Caller => leader, Holder.Target => target, _ => other };
            await world.Claim(holding);
            Assert.Null(world.RunOf(holding));
        }

        var sent = await world.SendAsync(leader, RemovePartyMember, 1);

        if (holder == Holder.None)
        {
            Assert.DoesNotContain(sent.Reply, message => message is RemovePartyMemberRefusal);
            Assert.Equal([leader.CharacterId, other.CharacterId], world.PartyMembers(leader));
        }
        else
        {
            Assert.Equal(new RemovePartyMemberRefusal(Refused), Assert.Single(sent.Reply));
            Assert.Equal([leader.CharacterId, target.CharacterId, other.CharacterId], world.PartyMembers(leader));
        }
    }

    private static void Recruit(World world, RaidSide member, SelectedSessionIdentity inviter, SelectedSessionIdentity invitee)
    {
        switch (member)
        {
            case RaidSide.Inviter: world.Recruit(world.Join(), inviter); break;
            case RaidSide.Invitee: world.Recruit(world.Join(), invitee); break;
            case RaidSide.Both: world.Recruit(world.Join(), inviter, invitee); break;
        }
    }
}
