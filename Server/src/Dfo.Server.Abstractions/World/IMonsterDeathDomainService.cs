using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public sealed record MonsterDeathSettlementRequest(SelectedSessionIdentity Reporter,
    IReadOnlyList<SelectedSessionIdentity> Participants, DungeonRunId RunId, long RoomVersion, ushort Actor);

public sealed record MonsterKillEffects(ExperienceAward? Award, QuestProgressSnapshot? QuestProgress,
    CommittedInventoryUpdateState? QuestItems, IReadOnlyList<InventoryRuntimeValueState> AccountMaterials)
{
    public IReadOnlyList<QuestProgressChange> QuestChanges { get; init; } = [];
    /// <summary>What the kill did to the worn growth weapon; null when nothing.</summary>
    public Dfo.Server.Abstractions.Inventory.EquipmentGrowthChange? EquipmentGrowth { get; init; }
}

public sealed record MonsterDeathParticipantResult(SelectedSessionIdentity Session,
    CharacterProgressionState Progress, CharacterSkillProtocolMirrorState SkillPoints,
    MonsterKillEffects Effects, AvailableQuestEntryState? AvailableQuests)
{
    public AccountHonorLevel Honor { get; init; } = AccountHonorLevel.Initial;
    public uint GrowthCapsuleExperience { get; init; }
}

/// <summary>The runtime change becomes available only after the surrounding transaction commits.</summary>
public interface ICommittedActorDeath
{
    DungeonActorDeathChange? Change { get; }
}

public sealed record MonsterDeathSettlementResult(IReadOnlyList<MonsterDeathParticipantResult> Participants,
    ICommittedActorDeath? Death = null)
{
    public TournamentActionResult? Tournament { get; init; }
    /// <summary>
    /// Whether this kill hunted the last outstanding target of the run's boss room entrance
    /// condition, so NOTI 0x0138 is due once it commits.
    /// </summary>
    public bool CompletesEntranceCondition { get; init; }
}

/// <param name="Items">The business slots the grant touched; the protocol projects them to wire slots.</param>
/// <param name="QuestProgress">Null when nothing was granted.</param>
public sealed record ObjectQuestReward(SelectedSessionIdentity Session,
    IReadOnlyList<Dfo.Server.Abstractions.Inventory.ItemDeliveryAddition> Items, QuestProgressSnapshot? QuestProgress);

/// <param name="Rewards">Null when the destruction was refused or already claimed.</param>
public sealed record ObjectDestructionResult(IReadOnlyList<ObjectQuestReward>? Rewards);

public interface IMonsterDeathDomainService
{
    ValueTask<MonsterDeathSettlementResult> SettleAsync(MonsterDeathSettlementRequest request, IEffectFootprintRecorder footprint, CancellationToken ct);

    /// <summary>
    /// Claims one breakable object of the current room and hands each recipient the quest items it
    /// rolled them. Runs inside the caller's write unit.
    /// </summary>
    /// <param name="recipients">
    /// The exact sessions frozen at the protocol boundary; every run participant, the reporter
    /// among them. They are revalidated here.
    /// </param>
    ValueTask<ObjectDestructionResult> DestroyObjectAsync(SelectedSessionIdentity reporter, DungeonRunId runId,
        long roomVersion, int objectCode, IReadOnlyList<SelectedSessionIdentity> recipients, CancellationToken ct);
}

public interface IMonsterKillRewardsDomainService
{
    ValueTask<MonsterKillEffects> ApplyAsync(SelectedSessionIdentity? session,
        Dfo.Server.Data.Accounts.AccountId accountId, CharacterId characterId, IdentifiedKill kill,
        int dungeonId, DungeonRunKind runKind, DungeonDifficulty difficulty, double weight, int partyMemberCount,
        Dfo.Server.Data.Parties.PartyKey partyKey, bool finalBoss, DungeonRunId? runId, RoomActorId? actor,
        int? worldMapId, IReadOnlyList<RolledDrop>? loot, IEffectFootprintRecorder footprint, CancellationToken ct);
}
