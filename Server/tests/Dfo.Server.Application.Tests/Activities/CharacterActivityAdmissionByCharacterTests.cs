using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;
using Recording = Dfo.Server.Application.Tests.Activities.CharacterActivityReadingTests.Recording;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// The admission for a judgement that holds a character and no session (spec-005 category d): the table's rows, in
/// their order, read by character; no current-selection restriction; and a program error for a reader or row that a
/// character alone cannot ask.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CharacterActivityAdmissionByCharacterTests
{
    private static readonly SelectedSessionIdentity Current = SelectedSessionIdentity.Create(new(1), new(1), new("activity-1"), 2, 10011);
    private static readonly CharacterId Other = new(9);

    [Fact]
    public void A_held_kind_refuses_in_row_order_and_nothing_after_it_is_asked()
    {
        var participation = new FakeKeyedReader(Dungeon, None);
        var seat = new FakeKeyedReader(IllusionTowerSeat, IllusionTowerSeat);
        var run = new FakeKeyedReader(OrdinaryRun, OrdinaryRun);

        // The dungeon entry row asks the participation, then the seat; the run is not in it.
        Assert.Equal(IllusionTowerSeat, Reading(run, seat, participation).ConflictOfCharacter(ActivityAdmission.DungeonEntry, Current.CharacterId, run, seat, participation));
        Assert.Equal((1, 1, 0), (participation.Calls, seat.Calls, run.Calls));

        // The boss tower entry row asks the run first; it is held, so the participation is not asked.
        Assert.Equal(OrdinaryRun, Reading(run, seat, participation).ConflictOfCharacter(ActivityAdmission.BossTowerEntry, Current.CharacterId, participation, run));
        Assert.Equal((1, 1, 1), (participation.Calls, seat.Calls, run.Calls));

        // Three participation kinds, one owner: asked once.
        var tower = new FakeKeyedReader(Dungeon, BossTowerDungeon);
        Assert.Equal(BossTowerDungeon, Reading(tower).ConflictOfCharacter(ActivityAdmission.OrdinaryEntryReservation, Current.CharacterId, tower));
        Assert.Equal(1, tower.Calls);
    }

    [Fact]
    public void Nothing_held_answers_null_after_asking_every_reader_of_the_row_once()
    {
        var participation = new FakeKeyedReader(Dungeon, OrdinaryDungeon);
        var seat = new FakeKeyedReader(IllusionTowerSeat, IllusionTowerSeat);
        var run = new FakeKeyedReader(OrdinaryRun, OrdinaryRun);

        Assert.Null(Reading(participation, seat, run).ConflictOfCharacter(ActivityAdmission.DungeonEntry, Other, participation, seat, run));
        Assert.Null(Reading(participation, seat, run).ConflictOfCharacter(ActivityAdmission.RunKindEntry, Other, run));
        Assert.Equal((1, 1, 1), (participation.Calls, seat.Calls, run.Calls));

        // A held kind the row does not name is no conflict: the reservation row names only the tower modes.
        Assert.Null(Reading(participation).ConflictOfCharacter(ActivityAdmission.OrdinaryEntryReservation, Current.CharacterId, participation));
    }

    /// <summary>A session-keyed reader cannot be asked about a character, whether its row names its kinds or not.</summary>
    [Fact]
    public void A_reader_that_does_not_read_by_character_is_a_program_error()
    {
        var bySession = new FakeReader(OrdinaryRun, OrdinaryRun);
        var refused = Assert.Throws<InvalidOperationException>(() =>
            Reading().ConflictOfCharacter(ActivityAdmission.RunKindEntry, Current.CharacterId, bySession));
        Assert.Contains(nameof(FakeReader), refused.Message);
        Assert.Equal(0, bySession.Calls);

        var run = new FakeKeyedReader(OrdinaryRun, OrdinaryRun);
        var trade = new FakeReader(TradeUnaccepted | TradeAccepted, TradeAccepted);
        Assert.Throws<InvalidOperationException>(() =>
            Reading().ConflictOfCharacter(ActivityAdmission.RunKindEntry, Current.CharacterId, run, trade));
        Assert.Equal((0, 0), (run.Calls, trade.Calls));

        // The expert store reader asks by session as well as by character.
        var store = (ICharacterActivityReader)RuntimeHelpers.GetUninitializedObject(typeof(ExpertStoreActivityReader));
        Assert.Throws<InvalidOperationException>(() =>
            Reading().ConflictOfCharacter(ActivityAdmission.ExpertJobCraft, Current.CharacterId, store));
    }

    /// <summary>A row naming a kind only a session can ask has no answer for a character alone.</summary>
    [Fact]
    public void A_row_naming_a_kind_no_reader_by_character_answers_is_a_program_error()
    {
        var participation = new FakeKeyedReader(Dungeon, OrdinaryDungeon);
        var seat = new FakeKeyedReader(DuelSeat | PracticeDuelSeat, None);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            Reading().ConflictOfCharacter(ActivityAdmission.CareerChange, Current.CharacterId, participation, seat));
        Assert.Contains(nameof(TradeAccepted), refused.Message);
        Assert.Throws<InvalidOperationException>(() => Reading().ConflictOfCharacter(ActivityAdmission.ExpertJobCraft, Current.CharacterId));
        Assert.Throws<InvalidOperationException>(() => Reading().ConflictOfCharacter(ActivityAdmission.PartyRaidRecruitment, Current.CharacterId));
        Assert.Equal((0, 0), (participation.Calls, seat.Calls));

        // Two readers answering the same kind stay a program error here too.
        Assert.Throws<InvalidOperationException>(() => Reading().ConflictOfCharacter(ActivityAdmission.RunKindEntry, Current.CharacterId,
            new FakeKeyedReader(OrdinaryRun, None), new FakeKeyedReader(OrdinaryRun, OrdinaryRun)));
    }

    /// <summary>
    /// Which registered readers read by character: those whose owner keys the kinds by character alone. The trade, the
    /// street assault, the expert store and the raid recruitment are asked by session.
    /// </summary>
    [Fact]
    public void The_readers_by_character_are_those_whose_owner_takes_a_character_alone()
    {
        var keyed = new ServiceCollection().AddActivities().Select(descriptor => descriptor.ServiceType)
            .Where(type => type.IsClass && typeof(ICharacterKeyedActivityReader).IsAssignableFrom(type)).Distinct().ToHashSet();

        Assert.Equal(new HashSet<Type>
        {
            typeof(DungeonParticipationActivityReader), typeof(IllusionTowerSeatActivityReader), typeof(BossTowerSeatActivityReader),
            typeof(OrdinaryRunActivityReader), typeof(DuelSeatActivityReader), typeof(PrivateStallActivityReader),
        }, keyed);
    }

    /// <summary>A reader by character reads a session through the same owner call, keyed by the session's character.</summary>
    [Fact]
    public void A_reader_by_character_reads_a_session_through_its_character()
    {
        var asked = new List<CharacterId>();
        var runs = Recording.Of<IDungeonRunQueryDomainService>((method, args) =>
        {
            if (method.Name != nameof(IDungeonRunQueryDomainService.Find) || args[0] is not CharacterId character)
                throw new NotSupportedException(method.Name);
            asked.Add(character);
            return null;
        });
        var reader = new OrdinaryRunActivityReader(runs);

        Assert.Equal(None, reader.Read(Current));
        Assert.Equal(None, reader.Read(Current.CharacterId));
        Assert.Equal([Current.CharacterId, Current.CharacterId], asked);
    }

    /// <summary>
    /// A character whose account has no current selection, its participation left behind, is still refused: the
    /// judgements asked by character always did. The session-keyed admission restricts to the current selection and
    /// answers nothing for the same session.
    /// </summary>
    [Fact]
    public async Task A_character_without_a_current_selection_whose_participation_stays_is_still_refused()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var scope = TestRequired.TransactionScope();
            var sessions = Sessions(selected: null);
            var activities = new CharacterActivityStore(scope, sessions);
            var participation = new DungeonParticipationDomainService(scope, activities);
            await using (var claim = scope.Begin())
            {
                Assert.True(participation.TryClaim([Current.CharacterId], new(DungeonParticipationMode.Ordinary, Guid.NewGuid())));
                await claim.CommitAsync(CancellationToken.None);
            }
            var held = new DungeonParticipationActivityReader(participation);
            var noSelection = new CharacterActivityReading(sessions, activities);

            Assert.Null(noSelection.Conflict(ActivityAdmission.TownItemAction, Current, held));
            Assert.Equal(OrdinaryDungeon, noSelection.ConflictOfCharacter(ActivityAdmission.TownItemAction, Current.CharacterId, held));
            Assert.Equal(OrdinaryDungeon, noSelection.ConflictOfCharacter(ActivityAdmission.DungeonEntry, Current.CharacterId,
                held, new IllusionTowerSeatActivityReader(TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>())));
            Assert.Null(noSelection.ConflictOfCharacter(ActivityAdmission.TownItemAction, Other, held));
        });
    }

    /// <summary>The reading over a session directory; with no argument, one that fails any question, so none is asked.</summary>
    /// <summary>
    /// The reading over a session directory that fails any question, so none is asked; its store holds what
    /// <paramref name="held"/> hold for <see cref="Current"/>'s character, as the owners they stand in for would write it.
    /// </summary>
    private static CharacterActivityReading Reading(params FakeKeyedReader[] held)
    {
        var sessions = Recording.Of<ISelectedSessionDomainService>((method, _) =>
            throw new InvalidOperationException($"An admission by character asked the session directory {method.Name}."));
        var store = new CharacterActivityStore(TestRequired.TransactionScope(), sessions);
        TestGameplay.Run(() =>
        {
            foreach (var kinds in held.Select(fake => fake.Held))
                if (kinds != None) store.Hold(kinds, Current.CharacterId, Current, ActivityWrite.Immediate);
        });
        return new(sessions, store);
    }

    /// <summary>A session directory whose only selection, if any, is <paramref name="selected"/>.</summary>
    private static ISelectedSessionDomainService Sessions(SelectedSessionIdentity? selected) =>
        Recording.Of<ISelectedSessionDomainService>((method, args) => (method.Name, args.FirstOrDefault()) switch
        {
            (nameof(ISelectedSessionDomainService.Find), AccountId account) =>
                selected is not null && selected.AccountId == account ? selected : null,
            (nameof(ISelectedSessionDomainService.FindByCharacter), CharacterId character) =>
                selected is not null && selected.CharacterId == character ? selected : null,
            _ => throw new NotSupportedException(method.Name),
        });

    /// <summary>Holds <paramref name="held"/> for <see cref="Current"/>'s character and nothing for any other.</summary>
    private sealed class FakeKeyedReader(CharacterActivity kinds, CharacterActivity held) : ICharacterKeyedActivityReader
    {
        public int Calls { get; private set; }

        public CharacterActivity Kinds => kinds;

        public CharacterActivity Held => held;

        public CharacterActivity Read(SelectedSessionIdentity session) =>
            throw new InvalidOperationException("An admission by character read a session.");

        public CharacterActivity Read(CharacterId character)
        {
            Calls++;
            return character == Current.CharacterId ? held : None;
        }
    }

    private sealed class FakeReader(CharacterActivity kinds, CharacterActivity held) : ICharacterActivityReader
    {
        public int Calls { get; private set; }

        public CharacterActivity Kinds => kinds;

        public CharacterActivity Read(SelectedSessionIdentity session)
        {
            Calls++;
            return held;
        }
    }
}
