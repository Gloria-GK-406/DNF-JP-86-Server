using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// The run store writes the ordinary run activity exactly as its own lookup answers it: from the run's publication to
/// its removal, for each entrant while their current party is the run's, whether or not they have left the run's room.
/// </summary>
public sealed partial class DungeonRunDomainServiceTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_run_is_in_the_activity_store_from_its_publication_to_its_removal()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var world = RunActivityWorld.Create();
            var party = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal).Run;
            var solo = world.Runs.PreparePartyEntry([SoloEntrant], Tutorial, DungeonDifficulty.Normal).Run;
            world.AssertHeld(DepartureLeader, DepartureMember, SoloEntrant);

            Assert.Equal([DepartureLeader.CharacterId, DepartureMember.CharacterId], await world.Runs.EndRunAsync(party.RunId));
            world.AssertHeld(SoloEntrant);
            world.AssertNotHeld(DepartureLeader, DepartureMember);

            Assert.True(await world.Runs.EndAsync(SoloEntrant.CharacterId, solo.RunId));
            world.AssertNotHeld(DepartureLeader, DepartureMember, SoloEntrant);
        });
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task An_entry_is_in_the_activity_store_once_its_transaction_commits_and_never_when_it_rolls_back()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var scope = TestRequired.TransactionScope();
            var world = RunActivityWorld.Create(scope);
            await using (scope.Begin())
            {
                _ = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal);
                world.AssertNotHeld(DepartureLeader, DepartureMember);
            }
            world.AssertNotHeld(DepartureLeader, DepartureMember);

            await using (var transaction = scope.Begin())
            {
                _ = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal);
                await transaction.CommitAsync(CancellationToken.None);
            }
            world.AssertHeld(DepartureLeader, DepartureMember);

            // The party's next run replaces it in one commit: both entrants stay in a run throughout.
            await using (var transaction = scope.Begin())
            {
                var next = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal).Run;
                await transaction.CommitAsync(CancellationToken.None);
                Assert.Equal(next.RunId, world.Runs.Find(DepartureMember.CharacterId)!.RunId);
            }
            world.AssertHeld(DepartureLeader, DepartureMember);
        });
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task An_entrant_holds_the_run_while_in_its_party_whether_or_not_they_left_its_room()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var world = RunActivityWorld.Create();
            var run = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal).Run;

            // Out of the party, the member no longer reaches the run, though their part of it has not ended yet.
            Assert.True(world.Parties.LeaveParty(DepartureMember.CharacterId).Succeeded);
            world.AssertHeld(DepartureLeader);
            world.AssertNotHeld(DepartureMember);
            Assert.True(await world.Runs.EndAsync(DepartureMember.CharacterId, run.RunId));
            world.AssertNotHeld(DepartureMember);

            // Back in the party, the released member reaches the run again: release does not take them out of it.
            world.Join(DepartureLeader, DepartureMember);
            Assert.Equal(run.RunId, world.Runs.Find(DepartureMember.CharacterId)!.RunId);
            world.AssertHeld(DepartureLeader, DepartureMember);

            // The leader leaves: the party stays the member's, and with it the run.
            Assert.True(world.Parties.LeaveParty(DepartureLeader.CharacterId).Succeeded);
            world.AssertHeld(DepartureMember);
            world.AssertNotHeld(DepartureLeader);

            // The last member leaves and the party dissolves: nobody reaches the run.
            Assert.True(world.Parties.LeaveParty(DepartureMember.CharacterId).Succeeded);
            world.AssertNotHeld(DepartureLeader, DepartureMember);
        });
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_solo_run_is_held_only_while_its_entrant_stands_in_no_real_party()
    {
        TestGameplay.Run(() =>
        {
            var world = RunActivityWorld.Create();
            _ = world.Runs.PreparePartyEntry([SoloEntrant], Tutorial, DungeonDifficulty.Normal);
            world.AssertHeld(SoloEntrant);

            world.Join(DepartureLeader, SoloEntrant);
            world.AssertNotHeld(SoloEntrant, DepartureLeader);

            Assert.True(world.Parties.LeaveParty(SoloEntrant.CharacterId).Succeeded);
            world.AssertHeld(SoloEntrant);
            world.AssertNotHeld(DepartureLeader);
        });
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_leased_squad_member_holds_the_squad_run_only_while_the_lease_keeps_them_in_that_squad()
    {
        TestGameplay.Run(() =>
        {
            var world = RunActivityWorld.Create();
            var lease = world.Parties.Rent(Guid.NewGuid(), 2);
            var (leader, member) = (PartyMember(DepartureLeader), PartyMember(DepartureMember));
            Assert.NotNull(world.Parties.Replace(lease, [new(1, [leader, member])]));
            _ = world.Runs.PreparePartyEntry([DepartureLeader, DepartureMember], Tutorial, DungeonDifficulty.Normal);
            world.AssertHeld(DepartureLeader, DepartureMember);

            Assert.NotNull(world.Parties.Replace(lease, [new(1, [leader]), new(2, [member])]));
            world.AssertHeld(DepartureLeader);
            world.AssertNotHeld(DepartureMember);

            Assert.NotNull(world.Parties.Replace(lease, [new(1, [leader, member])]));
            world.AssertHeld(DepartureLeader, DepartureMember);

            Assert.NotNull(world.Parties.Replace(lease, []));
            world.AssertNotHeld(DepartureLeader, DepartureMember);
        });
    }

    private static PartyCharacterSnapshot PartyMember(DungeonRunParticipant participant) =>
        new(participant.AccountId, participant.CharacterId, unchecked((ushort)participant.CharacterId.Value), new PartyDirectoryScope(11, 1, 1));

    /// <summary>A real party service and a run store over it, writing an activity store nothing else writes.</summary>
    private sealed class RunActivityWorld
    {
        private RunActivityWorld(PartyService parties, IDungeonRunDomainService runs, CharacterActivityStore activities) =>
            (this.Parties, this.Runs, this.Activities) = (parties, runs, activities);

        public PartyService Parties { get; }

        public IDungeonRunDomainService Runs { get; }

        public CharacterActivityStore Activities { get; }

        public static RunActivityWorld Create(Dfo.Server.Application.Transactions.DomainTransactionScope? scope = null)
        {
            scope ??= TestRequired.TransactionScope();
            var parties = TestParties.Create();
            var activities = new CharacterActivityStore(scope, TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>());
            var runs = TestParties.Runs(scope, parties, activities: activities);
            return new(parties, runs, activities);
        }

        /// <summary><paramref name="joining"/> joins <paramref name="inviter"/>'s party, forming it if needed.</summary>
        public void Join(DungeonRunParticipant inviter, DungeonRunParticipant joining)
        {
            var (from, to) = (PartyMember(inviter), PartyMember(joining));
            Assert.True(this.Parties.RequestInvite(from, to, new PartyInviteDisplayState(0, 0, 0, 0)).Succeeded);
            Assert.True(this.Parties.AcceptInvite(to, from).Succeeded);
        }

        public void AssertHeld(params DungeonRunParticipant[] participants) => this.AssertAnswer(true, participants);

        public void AssertNotHeld(params DungeonRunParticipant[] participants) => this.AssertAnswer(false, participants);

        // The store answers as the run lookup does, and both answer as the test expects.
        private void AssertAnswer(bool held, DungeonRunParticipant[] participants)
        {
            foreach (var participant in participants)
            {
                var character = participant.CharacterId;
                Assert.Equal((held, held ? CharacterActivity.OrdinaryRun : CharacterActivity.None),
                    (this.Runs.Find(character) is not null, this.Activities.ReadCharacter(character, CharacterActivity.OrdinaryRun)));
            }
        }
    }
}
