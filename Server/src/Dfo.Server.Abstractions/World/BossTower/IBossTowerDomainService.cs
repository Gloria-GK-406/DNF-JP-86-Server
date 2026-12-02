using Dfo.Server.Abstractions.Effects;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World.BossTower;

public sealed record BossTowerGroundItem(ushort Uid, ushort ActorUid, RolledDrop Rolled, bool Claimed = false);
public sealed record BossTowerSnapshot(Guid RunId, int DungeonId, ImmutableArray<TowerMember> Members,
    TowerRoomSnapshot Room, ImmutableArray<int> CompletedLevels, TowerCompletion? Completion, DateTimeOffset StartedAt) : ITowerRunSnapshot
{
    public int TotalLevels { get; init; } = 8;
    public int CurrentStage => Room.Level;
    public int LastClearedStage => CompletedLevels.IsEmpty ? 0 : CompletedLevels.Max();
    public ImmutableArray<int> NpcIds { get; init; } = [];
    public ImmutableArray<BossTowerGroundItem> GroundItems { get; init; } = [];
    public byte? PendingResultChoice { get; init; }
    public DateTimeOffset LoadDueAt { get; init; }
    public DateTimeOffset? ReturnDueAt { get; init; }
}
public sealed record BossTowerEntryResult(string? Rejection, BossTowerSnapshot? Run,
    IReadOnlyList<DungeonEntryInventoryChange> InventoryChanges)
{
    public ImmutableDictionary<CharacterId, int> SpentDragonCards { get; init; } = ImmutableDictionary<CharacterId, int>.Empty;
    public byte? BlockedSlot { get; init; }
    public DungeonEntryFailure? Failure { get; init; }
}
public sealed record BossTowerActionResult(bool Changed, BossTowerSnapshot? Run, TowerActor? KilledActor = null) : ITowerActionOutcome
{
    ITowerRunSnapshot? ITowerActionOutcome.Run => Run;
    public ImmutableArray<TowerKillReward> KillRewards { get; init; } = [];
    public ImmutableArray<BossTowerGroundItem> Drops { get; init; } = [];
    public bool SettlementCreated { get; init; }
    public ImmutableArray<TowerInventoryUpdate> InventoryUpdates { get; init; } = [];
    public int? GoldBalance { get; init; }
    public Dfo.Server.Abstractions.Quests.QuestProgressSnapshot? QuestProgress { get; init; }
}
public sealed record BossTowerPickupResult(BossTowerActionResult Action, ushort GroundUid, bool NoRoom = false);
public interface IBossTowerDomainService
{
    bool Supports(int dungeonId);
    BossTowerSnapshot? Find(SelectedSessionIdentity session);

    /// <summary>Removes the sampled run from runtime when a departure can no longer settle it safely.</summary>
    void QuarantineDeparture(BossTowerSnapshot sampled);
    bool IsInTower(CharacterId characterId);
    ValueTask<BossTowerEntryResult> EnterAsync(IReadOnlyList<TowerEntryMember> members,
        SelectedSessionIdentity leader, uint seed, CancellationToken ct, byte requestMode = 0,
        byte difficulty = 0, byte practiceMode = 0);
    ValueTask<BossTowerActionResult> LoadAsync(TowerActionContext context, CancellationToken ct);
    ValueTask<BossTowerActionResult> StartAsync(TowerActionContext context, CancellationToken ct);
    ValueTask<BossTowerActionResult> KillAsync(TowerActionContext context, ushort uid, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<BossTowerActionResult> NextLevelAsync(TowerActionContext context, byte targetX, byte targetY, CancellationToken ct);
    ValueTask<BossTowerPickupResult> PickupAsync(TowerActionContext context, ushort uid, CancellationToken ct);
    ValueTask<BossTowerActionResult> DieAsync(TowerActionContext context, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<BossTowerActionResult> LeaveAsync(TowerActionContext context, bool disconnected, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<BossTowerActionResult> SynchronizeLeaderAsync(TowerActionContext context, SelectedSessionIdentity leader, CancellationToken ct);
    ValueTask<bool> CanRetryAsync(TowerActionContext context, CancellationToken ct);
    ValueTask<BossTowerActionResult> SelectResultAsync(TowerActionContext context, byte option, CancellationToken ct);
    ValueTask<BossTowerActionResult> ReleaseForSelectionAsync(TowerActionContext context, int requestedDungeonId, CancellationToken ct);
    IReadOnlyList<TowerActionContext> FindReturnsDue(DateTimeOffset now);
    bool CanShop(SelectedSessionIdentity session, int npcId, int shopId);
}
public interface IBossTowerDepartureSink
{
    ValueTask DepartedAsync(BossTowerActionResult action, CancellationToken ct);
}
public interface IBossTowerRewardRuleService
{
    ValueTask<uint> KillExperienceAsync(int characterLevel, byte actorType, CancellationToken ct);
    ValueTask<uint> ClearExperienceAsync(int characterLevel, int stage, CancellationToken ct);
    ValueTask<ImmutableArray<TowerRewardCandidate>> CandidatesAsync(int characterLevel, int stage, ulong seed, CancellationToken ct);
}
public interface IBossTowerRewardDomainService
{
    ValueTask<ImmutableArray<TowerKillReward>> KillAsync(BossTowerSnapshot run, TowerActor actor, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<TowerSettlementReceipt> SettleAsync(BossTowerSnapshot run, ulong seed, IEffectFootprintRecorder footprint, CancellationToken ct);
}
