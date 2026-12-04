using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public static class MoroLaboratory
{
    public const int DungeonId = 4130;
    public const int WorldMapId = 111;
    public const int DefenseMapId = 25643;
    public const int TowerObjectId = 54948;
    public const int FragmentItemId = 490002385;
    public const int DailyEntries = 3;
}

public interface IMoroLaboratoryEntryDomainService
{
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}

public sealed record MoroLaboratoryDefenseDeadline(DungeonRunId RunId, long RoomVersion, DateTimeOffset At);

public sealed record MoroLaboratoryDefenseResult(bool? Won, int RewardFragments = 0);

public interface IMoroLaboratoryDefenseDomainService
{
    IReadOnlyList<MoroLaboratoryDefenseDeadline> PendingDefenses();
    ValueTask<MoroLaboratoryDefenseResult> FinishAsync(MoroLaboratoryDefenseDeadline deadline,
        IReadOnlyList<SelectedSessionIdentity> recipients, CancellationToken ct);
}
