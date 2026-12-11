using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>The target and reward selected for one ordinary dungeon run's capture-object mission.</summary>
public sealed record CaptureObjectMissionPlan(MazeCell Cell, int MonsterCode, byte RewardRow, int RewardItemId, int RewardCount,
    DateTimeOffset? Deadline);

public readonly record struct CaptureObjectMissionResult(bool Captured, bool Succeeded, byte RewardRow);

/// <summary>
/// Decides whether an ordinary run carries the client's capture-object mission (NOTI <c>0x0266</c>/<c>0x0267</c>) and
/// grants its reward. The client configures one mission, so at most one source may be registered.
/// </summary>
public interface ICaptureObjectMissionSource
{
    ValueTask<CaptureObjectMissionPlan?> PlanAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
        DateTimeOffset startedAt, CancellationToken ct);

    /// <summary>Runs inside the clear settlement for one recipient whose mission succeeded.</summary>
    ValueTask RewardAsync(DungeonRunState run, CaptureObjectMissionPlan plan, CharacterId recipient, DateTimeOffset now,
        CancellationToken ct);
}

/// <summary>The dungeon side of the mission: placing the plan on the layout and judging the capture at settlement.</summary>
public interface ICaptureObjectMissionDomainService
{
    ValueTask<DungeonLayout> PrepareAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
        DateTimeOffset startedAt, CancellationToken ct);

    ValueTask<CaptureObjectMissionResult?> SettleAsync(DungeonRunState run, CharacterId recipient, DateTimeOffset now,
        CancellationToken ct);
}
