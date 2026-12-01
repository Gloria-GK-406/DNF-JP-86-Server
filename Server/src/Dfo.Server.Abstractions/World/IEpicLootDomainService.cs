using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public enum EpicLootOpeningStatus { OrdinaryPickup, Opened, SameDropPending, AnotherDropPending, Ineligible }

public sealed record EpicLootOpening(EpicLootOpeningStatus Status)
{
    public int ItemId { get; init; }
    public IReadOnlyList<SelectedSessionIdentity> Members { get; init; } = [];
}

public sealed record EpicLootRoll(SelectedSessionIdentity Member, int Points);

public sealed record EpicLootWinner(SelectedSessionIdentity Member, byte Slot);

public sealed record EpicLootSettlement(
    DungeonRunId RunId, long RoomVersion, DungeonGroundItem Item, IReadOnlyList<SelectedSessionIdentity> Members,
    IReadOnlyList<EpicLootRoll> Rolls, EpicLootWinner? Winner, bool Cancelled = false);

public sealed record EpicLootChoice(bool Accepted, EpicLootSettlement? Settlement);

/// <summary>Shared epic allocation decisions, serialized on the gameplay executor.</summary>
public interface IEpicLootDomainService
{
    IReadOnlyList<DungeonRunId> PendingRuns();
    EpicLootOpening TryOpen(DungeonRunState run, SelectedSessionIdentity actor, ushort drop,
        IReadOnlyList<SelectedSessionIdentity> currentMembers);
    EpicLootChoice Choose(DungeonRunState run, SelectedSessionIdentity actor, bool need,
        IReadOnlyList<SelectedSessionIdentity> currentMembers);
    EpicLootSettlement? Advance(DungeonRunId runId, DungeonRunState? run,
        IReadOnlyList<SelectedSessionIdentity> currentMembers);
}
