using System.Collections.Frozen;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Activities;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Activities;

/// <summary>Which activities each action conflicts with, and in what order; the one place this is written.</summary>
/// <remarks>
/// <para>
/// Each row keeps the order in which its caller checks conflicts. Separate rows preserve differences between
/// callers, including checks that project the same occupancy to different refusals.
/// </para>
/// <para>
/// Not here: preconditions other owners answer (town standing, parties, channel, lobby readiness, the guardian altar's
/// selection window), an owner's check of its own occupancy (a tower's own seat, an open stall, a trade, a duel room's
/// own seat, a raid membership, a pending street assault), a transaction's own staged reservation, and exemptions
/// that compare run identity; the judgement keeps those where they are. What a conflict is refused with is the
/// judgement's too.
/// </para>
/// </remarks>
internal static class ActivityAdmissionTable
{
    /// <summary>One action's conflicts, first asked first.</summary>
    internal sealed record Row(string Source, ImmutableArray<CharacterActivity> Conflicts)
    {
        /// <summary>Every kind the row names.</summary>
        public CharacterActivity Kinds { get; } = Conflicts.Aggregate(None, (kinds, kind) => kinds | kind);

        /// <summary>The first conflict <paramref name="held"/> contains; null when it contains none.</summary>
        public CharacterActivity? FirstConflict(CharacterActivity held)
        {
            foreach (var kind in Conflicts)
                if ((held & kind) != None)
                    return kind;
            return null;
        }
    }

    internal static readonly FrozenDictionary<ActivityAdmission, Row> Rows = new Dictionary<ActivityAdmission, Row>
    {
        // DungeonAdmissionDomainService.PrepareAsync: the participation, then the illusion tower seat, per member.
        { ActivityAdmission.DungeonEntry, new("P1", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon, IllusionTowerSeat]) },
        // The same point for a member the Anton raid map change exempts from its own participation. Whether it is exempt
        // compares run identity and stays with dungeon admission.
        { ActivityAdmission.RaidTransferEntry, new("P1", [IllusionTowerSeat]) },
        // The same point's mirror branch, asked besides the entry row.
        { ActivityAdmission.MirrorEntry, new("P1", [OrdinaryRun]) },
        // IllusionTowerDomainService.EnterAsync, per member. The tower's own seat and this transaction's reserved
        // ordinary entries stay with the tower.
        { ActivityAdmission.IllusionTowerEntry, new("P2", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon, OrdinaryRun]) },
        // IllusionTowerDomainService.TryReserveOrdinaryEntry: only the tower modes; an ordinary participation is replaced
        // by an ordinary entry. The illusion tower's own seat stays with the tower.
        { ActivityAdmission.OrdinaryEntryReservation, new("P3", [IllusionTowerDungeon, BossTowerDungeon]) },
        // BossTowerDomainService.EnterAsync, per member, before the common dungeon admission check. The tower's own seat stays with the tower.
        { ActivityAdmission.BossTowerEntry, new("P4", [OrdinaryRun, OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // GuardianAltarDomainService.OpenAsync; the store is asked by character.
        { ActivityAdmission.GuardianAltarOpening, new("P5", [OrdinaryRun, OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon, ExpertStoreOfCharacter]) },
        // PrivateStoreDomainService.OpenAsync; the store is asked by session. An open stall stays with the stall owner.
        { ActivityAdmission.PrivateStoreOpening, new("P6", [ExpertStoreOfSession]) },
        // ExpertStoreGameplayDomainService.OpenAsync; the store is asked by character.
        { ActivityAdmission.ExpertStoreOpening, new("P7", [PrivateStall, ExpertStoreOfCharacter]) },
        // CareerChangeDomainService.ChangeAsync: the first three refuse as the wrong place, the trade as trading; only an
        // accepted trade counts.
        { ActivityAdmission.CareerChange, new("P9", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon, DuelSeat, TradeAccepted]) },
        // StreetAssaultInvitationDomainService, both sides asked; any trade counts. A pending invitation stays with the
        // invitation owner.
        { ActivityAdmission.StreetAssaultInvitation, new("P10", [DuelSeat, TradeUnaccepted, TradeAccepted]) },
        // ExpertJobDomainService, giving up.
        { ActivityAdmission.ExpertJobGiveUp, new("P19", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // ExpertJobProductionOperations, for every production action (learning, crafting, extracting): only the
        // participation. Learning refuses it with another code than crafting, so the store is a row of its own.
        { ActivityAdmission.ExpertJobProduction, new("P20", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // The same operations' crafting and bead crafting, after the row above; the store is asked by character.
        { ActivityAdmission.ExpertJobCraft, new("P20", [ExpertStoreOfCharacter]) },
        // EnchanterStoreOperations and DisjointerOperations; the store is asked by session.
        { ActivityAdmission.ExpertMachineMaintenance, new("P21", [ExpertStoreOfSession]) },
        // The seven town item actions (emancipation, avatar treatment, expansion, cargo transfer, avatar conversion,
        // lucky character burning, item use place).
        { ActivityAdmission.TownItemAction, new("P22", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // NpcShopDomainService outside the boss tower; which shop branch applies is the shop's dispatch.
        { ActivityAdmission.NpcShop, new("P23", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // ItemUseEffectDomainService: only the boss tower mode.
        { ActivityAdmission.ApcSummon, new("P24", [BossTowerDungeon]) },
        // GrowthCapsules: only the run.
        { ActivityAdmission.GrowthCapsule, new("P25", [OrdinaryRun]) },
        // TeleportConsumableDomainService: only the run.
        { ActivityAdmission.TeleportConsumable, new("P26", [OrdinaryRun]) },
        // The run kind engines' check before the common dungeon admission check: only the run. The giant dragon's rechallenge exemption
        // compares run identity and stays with the engine.
        { ActivityAdmission.RunKindEntry, new("P27", [OrdinaryRun]) },
        // GuardianAltarDomainService inside its selection window: only the run.
        { ActivityAdmission.GuardianAltarProgress, new("P28", [OrdinaryRun]) },
        { ActivityAdmission.AdventurerTraining, new("P29", [OrdinaryRun, OrdinaryDungeon, IllusionTowerDungeon,
            BossTowerDungeon, DuelSeat, StreetAssaultBattle, TradeAccepted, PrivateStall, ExpertStoreOfSession]) },
        // Party request and answer: either side's seat, practice rooms included.
        { ActivityAdmission.PartyDuelSeat, new("Q1, Q5", [DuelSeat]) },
        // Party request, answer, settings, leaving, removal and leader change: the raid recruitment, held places excluded.
        { ActivityAdmission.PartyRaidRecruitment, new("Q3, Q5, Q6, Q7", [RaidRecruitment]) },
        // Party request and answer: either side's run; the towers are not runs.
        { ActivityAdmission.PartyRun, new("Q4, Q5", [OrdinaryRun]) },
        // Removing a party member: any candidate's participation.
        { ActivityAdmission.PartyMemberRemoval, new("Q8", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        { ActivityAdmission.StaminaRecovery, new("Q11", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // Every guild volunteer change; using one requires a run instead, which is a precondition, not a conflict.
        { ActivityAdmission.GuildVolunteerChange, new("Q12", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        { ActivityAdmission.CargoSort, new("Q13", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        { ActivityAdmission.AccountStrikerSelection, new("Q14", [OrdinaryDungeon, IllusionTowerDungeon, BossTowerDungeon]) },
        // Using a stackable item: only a practice room seat.
        { ActivityAdmission.StackableItemUse, new("Q15", [PracticeDuelSeat]) },
        { ActivityAdmission.Fishing, new("P95", [DuelSeat, StreetAssaultBattle, TradeAccepted, PrivateStall, ExpertStoreOfSession]) },
    }.ToFrozenDictionary();

    internal static Row RowOf(ActivityAdmission action) =>
        Rows.TryGetValue(action, out var row) ? row : throw new ArgumentOutOfRangeException(nameof(action), action, "No admission row.");

    /// <summary>The first kind of <paramref name="action"/>'s row <paramref name="held"/> contains; null when none.</summary>
    internal static CharacterActivity? FirstConflict(ActivityAdmission action, CharacterActivity held) => RowOf(action).FirstConflict(held);
}
