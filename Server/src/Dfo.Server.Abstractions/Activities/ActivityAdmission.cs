using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Activities;

/// <summary>An action whose admission asks which activities the acting session holds; one row of the admission table each.</summary>
/// <remarks>
/// A judgement that asks different activities at different steps, with other preconditions or other refusals in
/// between, has one action per step. What a conflict is refused with stays with the judgement.
/// </remarks>
public enum ActivityAdmission
{
    /// <summary>Entering a dungeon, for a member the Anton raid map change does not exempt.</summary>
    DungeonEntry,

    /// <summary>Entering a dungeon, for a member the Anton raid map change exempts from its own participation.</summary>
    RaidTransferEntry,

    /// <summary>What a mirror dungeon entry asks on top of <see cref="DungeonEntry"/>.</summary>
    MirrorEntry,

    /// <summary>Entering the illusion tower.</summary>
    IllusionTowerEntry,

    /// <summary>Reserving an ordinary dungeon entry against the towers in the entry transaction.</summary>
    OrdinaryEntryReservation,

    /// <summary>Entering the boss tower.</summary>
    BossTowerEntry,

    /// <summary>Opening the guardian altar.</summary>
    GuardianAltarOpening,

    /// <summary>Putting up a private stall.</summary>
    PrivateStoreOpening,

    /// <summary>Opening an expert store.</summary>
    ExpertStoreOpening,

    /// <summary>Changing career.</summary>
    CareerChange,

    /// <summary>Sending or answering a street assault invitation; asked of each side.</summary>
    StreetAssaultInvitation,

    /// <summary>Giving up an expert job.</summary>
    ExpertJobGiveUp,

    /// <summary>Producing with an expert job, whatever is produced.</summary>
    ExpertJobProduction,

    /// <summary>Crafting with an expert job, which on top of <see cref="ExpertJobProduction"/> may not happen while a store is open.</summary>
    ExpertJobCraft,

    /// <summary>Maintaining an expert machine.</summary>
    ExpertMachineMaintenance,

    /// <summary>An item action that may only happen in town: emancipation, avatar treatment and conversion, expansion, cargo moves, burning, item use place.</summary>
    TownItemAction,

    /// <summary>Buying from or selling to an NPC shop outside the boss tower.</summary>
    NpcShop,

    /// <summary>Summoning an APC with an item.</summary>
    ApcSummon,

    /// <summary>Using a growth capsule.</summary>
    GrowthCapsule,

    /// <summary>Using a teleport consumable.</summary>
    TeleportConsumable,

    /// <summary>A dungeon kind's own check before its entry asks <see cref="DungeonEntry"/>.</summary>
    RunKindEntry,

    /// <summary>Changing guardian altar progress inside its selection window.</summary>
    GuardianAltarProgress,

    /// <summary>A party request or answer, as far as duel seats go; asked of each side.</summary>
    PartyDuelSeat,

    /// <summary>A party request, answer or change, as far as raid recruitment goes.</summary>
    PartyRaidRecruitment,

    /// <summary>A party request or answer, as far as dungeon runs go; asked of each side.</summary>
    PartyRun,

    /// <summary>Removing a party member; asked of every candidate.</summary>
    PartyMemberRemoval,

    /// <summary>Recovering stamina.</summary>
    StaminaRecovery,

    /// <summary>Registering, removing, renting or cancelling a guild volunteer.</summary>
    GuildVolunteerChange,

    /// <summary>Sorting a cargo.</summary>
    CargoSort,

    /// <summary>Selecting an account striker.</summary>
    AccountStrikerSelection,

    /// <summary>Using a stackable item.</summary>
    StackableItemUse,

    /// <summary>Taking part in town fishing or exchanging its catches.</summary>
    Fishing,

    /// <summary>Playing the adventurer training activity from a public town area.</summary>
    AdventurerTraining,
}

/// <summary>Answers whether an action conflicts with what a selected session is doing.</summary>
/// <remarks>Read-only, like <see cref="ICharacterActivityQuery"/>, and answered from the one admission table.</remarks>
public interface ICharacterActivityAdmission
{
    /// <summary>
    /// The first activity the session holds that <paramref name="action"/> conflicts with, in the order the admission
    /// table gives; null when it holds none of them or is not its account's current selection.
    /// </summary>
    CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session);
}
