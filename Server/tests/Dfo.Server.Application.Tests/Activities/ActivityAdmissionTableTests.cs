using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Application.Activities;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// spec-005 AC-004: the admission table, row by row, as TASK-04 reads it off the admission recheck; and the order in
/// which a row answers.
/// </summary>
/// <remarks>
/// The expected table is written out again here on purpose: a row changed in production must be changed here too, so
/// a slip in either is a failure rather than a new behaviour. It proves only that the table is the one planned, not
/// that the plan matches the judgements; the characterization tests and the migration's review do that.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class ActivityAdmissionTableTests
{
    private static readonly CharacterActivity[] Participation = [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon];

    private static readonly Dictionary<ActivityAdmission, (string Source, CharacterActivity[] Conflicts)> Expected = new()
    {
        [ActivityAdmission.DungeonEntry] = ("P1", [.. Participation, IllusionTowerSeat]),
        [ActivityAdmission.RaidTransferEntry] = ("P1", [IllusionTowerSeat]),
        [ActivityAdmission.MirrorEntry] = ("P1", [OrdinaryRun]),
        [ActivityAdmission.IllusionTowerEntry] = ("P2", [.. Participation, OrdinaryRun]),
        [ActivityAdmission.OrdinaryEntryReservation] = ("P3", [IllusionTowerDungeon, BossTowerDungeon]),
        [ActivityAdmission.BossTowerEntry] = ("P4", [OrdinaryRun, .. Participation]),
        [ActivityAdmission.GuardianAltarOpening] = ("P5", [OrdinaryRun, .. Participation, ExpertStoreOfCharacter]),
        [ActivityAdmission.PrivateStoreOpening] = ("P6", [ExpertStoreOfSession]),
        [ActivityAdmission.ExpertStoreOpening] = ("P7", [PrivateStall, ExpertStoreOfCharacter]),
        [ActivityAdmission.CareerChange] = ("P9", [.. Participation, DuelSeat, TradeAccepted]),
        [ActivityAdmission.StreetAssaultInvitation] = ("P10", [DuelSeat, TradeUnaccepted, TradeAccepted]),
        [ActivityAdmission.ExpertJobGiveUp] = ("P19", Participation),
        [ActivityAdmission.ExpertJobProduction] = ("P20", Participation),
        [ActivityAdmission.ExpertJobCraft] = ("P20", [ExpertStoreOfCharacter]),
        [ActivityAdmission.ExpertMachineMaintenance] = ("P21", [ExpertStoreOfSession]),
        [ActivityAdmission.TownItemAction] = ("P22", Participation),
        [ActivityAdmission.NpcShop] = ("P23", Participation),
        [ActivityAdmission.ApcSummon] = ("P24", [BossTowerDungeon]),
        [ActivityAdmission.GrowthCapsule] = ("P25", [OrdinaryRun]),
        [ActivityAdmission.TeleportConsumable] = ("P26", [OrdinaryRun]),
        [ActivityAdmission.RunKindEntry] = ("P27", [OrdinaryRun]),
        [ActivityAdmission.GuardianAltarProgress] = ("P28", [OrdinaryRun]),
        [ActivityAdmission.AdventurerTraining] = ("P29", [OrdinaryRun, .. Participation,
            DuelSeat, StreetAssaultBattle, TradeAccepted, PrivateStall, ExpertStoreOfSession]),
        [ActivityAdmission.PartyDuelSeat] = ("Q1, Q5", [DuelSeat]),
        [ActivityAdmission.PartyRaidRecruitment] = ("Q3, Q5, Q6, Q7", [RaidRecruitment]),
        [ActivityAdmission.PartyRun] = ("Q4, Q5", [OrdinaryRun]),
        [ActivityAdmission.PartyMemberRemoval] = ("Q8", Participation),
        [ActivityAdmission.StaminaRecovery] = ("Q11", Participation),
        [ActivityAdmission.GuildVolunteerChange] = ("Q12", Participation),
        [ActivityAdmission.CargoSort] = ("Q13", Participation),
        [ActivityAdmission.AccountStrikerSelection] = ("Q14", Participation),
        [ActivityAdmission.StackableItemUse] = ("Q15", [PracticeDuelSeat]),
        [ActivityAdmission.Fishing] = ("P95", [DuelSeat, StreetAssaultBattle, TradeAccepted, PrivateStall, ExpertStoreOfSession]),
    };

    public static TheoryData<ActivityAdmission> Actions() => new(Enum.GetValues<ActivityAdmission>());

    [Fact]
    public void Every_action_has_exactly_the_planned_row()
    {
        Assert.Equal(Enum.GetValues<ActivityAdmission>().Order(), ActivityAdmissionTable.Rows.Keys.Order());
        Assert.Equal(Expected.Keys.Order(), ActivityAdmissionTable.Rows.Keys.Order());
        Assert.All(Expected, expected =>
        {
            var row = ActivityAdmissionTable.RowOf(expected.Key);
            Assert.Equal(expected.Value.Source, row.Source);
            Assert.Equal(expected.Value.Conflicts, row.Conflicts);
        });
    }

    [Fact]
    public void Every_row_names_its_judgement_points_and_single_kinds_once()
    {
        Assert.All(ActivityAdmissionTable.Rows, entry =>
        {
            Assert.Matches(new Regex(@"^[PQ]\d+(, [PQ]\d+)*$"), entry.Value.Source);
            Assert.NotEmpty(entry.Value.Conflicts);
            Assert.All(entry.Value.Conflicts, kind => Assert.True(IsSingle(kind), $"{entry.Key}: {kind} is not a single kind"));
            Assert.Equal(entry.Value.Conflicts.Length, entry.Value.Conflicts.Distinct().Count());
        });
    }

    /// <summary>Whatever else is held, the row answers the first of its conflicts that is held, and nothing outside the row conflicts.</summary>
    [Theory]
    [MemberData(nameof(Actions))]
    public void A_row_answers_its_first_held_conflict_and_ignores_every_other_kind(ActivityAdmission action)
    {
        var row = ActivityAdmissionTable.RowOf(action);
        var outside = CharacterActivityReading.All & ~row.Kinds;

        Assert.Null(ActivityAdmissionTable.FirstConflict(action, None));
        Assert.Null(ActivityAdmissionTable.FirstConflict(action, outside));
        for (var first = 0; first < row.Conflicts.Length; first++)
        {
            var held = row.Conflicts.Skip(first).Aggregate(outside, (all, kind) => all | kind);
            Assert.Equal(row.Conflicts[first], ActivityAdmissionTable.FirstConflict(action, held));
            Assert.Equal(row.Conflicts[first], ActivityAdmissionTable.FirstConflict(action, row.Conflicts[first]));
        }
    }

    [Fact]
    public void A_mixed_holding_is_answered_in_row_order_not_bit_order()
    {
        // The career change refuses a participation as the wrong place before an accepted trade as trading.
        Assert.Equal(BossTowerDungeon, ActivityAdmissionTable.FirstConflict(ActivityAdmission.CareerChange, TradeAccepted | BossTowerDungeon));
        // The boss tower asks the run before the participation a run always claims.
        Assert.Equal(OrdinaryRun, ActivityAdmissionTable.FirstConflict(ActivityAdmission.BossTowerEntry, OrdinaryDungeon | OrdinaryRun));
        // The guardian altar asks the run before the store.
        Assert.Equal(OrdinaryRun, ActivityAdmissionTable.FirstConflict(ActivityAdmission.GuardianAltarOpening, ExpertStoreOfCharacter | OrdinaryRun));
    }

    [Fact]
    public void An_action_without_a_row_is_a_program_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivityAdmissionTable.RowOf((ActivityAdmission)999));

    private static bool IsSingle(CharacterActivity kind) => kind != None && ((int)kind & ((int)kind - 1)) == 0;
}
