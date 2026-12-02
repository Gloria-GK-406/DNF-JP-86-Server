using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;
using Recording = Dfo.Server.Application.Tests.Activities.CharacterActivityReadingTests.Recording;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// The admission for a judgement that holds a character and no session: the table's rows, in their order, read by
/// character from the store; no current-selection restriction; and a program error for a row a character alone
/// cannot ask.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CharacterActivityAdmissionByCharacterTests
{
    private static readonly SelectedSessionIdentity Current = SelectedSessionIdentity.Create(new(1), new(1), new("activity-1"), 2, 10011);
    private static readonly CharacterId Other = new(9);

    [Fact]
    public void A_held_kind_refuses_in_row_order()
    {
        // The dungeon entry row names the participation, then the seat; the run is not in it.
        Assert.Equal(IllusionTowerSeat, Reading(OrdinaryRun | IllusionTowerSeat).ConflictOfCharacter(ActivityAdmission.DungeonEntry, Current.CharacterId));
        Assert.Equal(OrdinaryDungeon, Reading(OrdinaryRun | IllusionTowerSeat | OrdinaryDungeon)
            .ConflictOfCharacter(ActivityAdmission.DungeonEntry, Current.CharacterId));

        // The boss tower entry row names the run first.
        Assert.Equal(OrdinaryRun, Reading(OrdinaryRun | BossTowerDungeon).ConflictOfCharacter(ActivityAdmission.BossTowerEntry, Current.CharacterId));
        Assert.Equal(BossTowerDungeon, Reading(BossTowerDungeon).ConflictOfCharacter(ActivityAdmission.OrdinaryEntryReservation, Current.CharacterId));
    }

    [Fact]
    public void Nothing_held_by_the_character_answers_null()
    {
        var reading = Reading(OrdinaryDungeon | IllusionTowerSeat | OrdinaryRun);

        Assert.Null(reading.ConflictOfCharacter(ActivityAdmission.DungeonEntry, Other));
        Assert.Null(reading.ConflictOfCharacter(ActivityAdmission.RunKindEntry, Other));

        // A held kind the row does not name is no conflict: the reservation row names only the tower modes.
        Assert.Null(reading.ConflictOfCharacter(ActivityAdmission.OrdinaryEntryReservation, Current.CharacterId));
    }

    /// <summary>A row naming a kind only a session can ask has no answer for a character alone, held or not.</summary>
    [Fact]
    public void A_row_naming_a_kind_keyed_by_session_is_a_program_error()
    {
        var refused = Assert.Throws<InvalidOperationException>(() =>
            Reading(OrdinaryDungeon).ConflictOfCharacter(ActivityAdmission.CareerChange, Current.CharacterId));
        Assert.Contains(nameof(TradeAccepted), refused.Message);
        Assert.Throws<InvalidOperationException>(() => Reading(None).ConflictOfCharacter(ActivityAdmission.PartyRaidRecruitment, Current.CharacterId));
        Assert.Throws<InvalidOperationException>(() => Reading(None).ConflictOfCharacter(ActivityAdmission.PrivateStoreOpening, Current.CharacterId));
    }

    /// <summary>
    /// Which rows a character alone can ask: exactly those whose every kind its owner keys by character. The expert
    /// store held by character is one such kind, so a row naming only it can be asked by character too.
    /// </summary>
    [Fact]
    public void A_row_can_be_asked_by_character_exactly_when_every_kind_of_it_is_keyed_by_character()
    {
        var reading = Reading(None);
        foreach (var (action, row) in ActivityAdmissionTable.Rows)
        {
            if ((row.Kinds & CharacterActivityKeys.BySession) == None) Assert.Null(reading.ConflictOfCharacter(action, Other));
            else Assert.Throws<InvalidOperationException>(() => reading.ConflictOfCharacter(action, Other));
        }
        Assert.Equal(ExpertStoreOfCharacter, Reading(ExpertStoreOfCharacter).ConflictOfCharacter(ActivityAdmission.ExpertJobCraft, Current.CharacterId));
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
            var noSelection = new CharacterActivityReading(sessions, activities);

            Assert.Null(noSelection.Conflict(ActivityAdmission.TownItemAction, Current));
            Assert.Equal(OrdinaryDungeon, noSelection.ConflictOfCharacter(ActivityAdmission.TownItemAction, Current.CharacterId));
            Assert.Equal(OrdinaryDungeon, noSelection.ConflictOfCharacter(ActivityAdmission.DungeonEntry, Current.CharacterId));
            Assert.Null(noSelection.ConflictOfCharacter(ActivityAdmission.TownItemAction, Other));
        });
    }

    /// <summary>
    /// The reading over a session directory that fails any question, so none is asked; its store holds
    /// <paramref name="held"/> for <see cref="Current"/>'s character, as the owners would write it.
    /// </summary>
    private static CharacterActivityReading Reading(CharacterActivity held)
    {
        var sessions = Recording.Of<ISelectedSessionDomainService>((method, _) =>
            throw new InvalidOperationException($"An admission by character asked the session directory {method.Name}."));
        var store = new CharacterActivityStore(TestRequired.TransactionScope(), sessions);
        if (held != None) TestGameplay.Run(() => store.Hold(held, Current.CharacterId, Current, ActivityWrite.Immediate));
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
}
