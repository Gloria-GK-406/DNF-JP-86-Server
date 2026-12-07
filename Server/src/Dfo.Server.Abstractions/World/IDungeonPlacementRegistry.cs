using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Abstractions.World;

/// <summary>Registers a room placement rule under the feature that owns it.</summary>
public interface IDungeonPlacementRegistry
{
    void Register(IDungeonPlacementRule rule);
    bool Unregister(string owner);
}

public interface IDungeonPlacementRule
{
    string Owner { get; }

    /// <summary>Null means disabled. A changed revision invalidates the rule's unmaterialized placements.</summary>
    ValueTask<long?> ActiveRevisionAsync(DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Chooses cells once at entry. An optional map filter is evaluated against the actual room map.</summary>
    ValueTask<IReadOnlyList<DungeonPlacement>> PlanAsync(DungeonPlacementContext context, CancellationToken cancellationToken);
}

public sealed record DungeonPlacementContext(
    DungeonLayout Layout, IReadOnlyList<DungeonRunParticipant> Participants, DateTimeOffset StartedAt);

public abstract record DungeonPlacement(MazeCell Cell, int? MapId)
{
    public sealed record Breakable(DungeonObjectSpawn Spawn, int? MapId = null) : DungeonPlacement(Spawn.Cell, MapId);

    public sealed record Monster(MazeCell Cell, DungeonRoomActor Actor, int? MapId = null) : DungeonPlacement(Cell, MapId);
}

public sealed record PlannedDungeonPlacement(
    string Owner, long Registration, long ActiveRevision, DungeonPlacement Placement);
