using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public static class MoroLaboratory
{
    public const int DungeonId = 4130;
    public const int EventId = DungeonId;
    public const int WorldMapId = 111;
    public const int DefenseMapId = 25643;
    public const int TowerObjectId = 54948;
    public const int FragmentItemId = 490002385;
}

public sealed record TownNpcPlacement(byte TownId, byte AreaId, TownNpcPosition Position, bool FacesLeft);

public sealed record TownNpcDisplay(TownNpcPlacement Placement, bool Visible);

public interface IMoroLaboratoryTownNpcDomainService
{
    ValueTask<TownNpcDisplay?> ReadDisplayAsync(byte townId, byte areaId, DateTimeOffset? at, CancellationToken ct);
}

public interface IMoroLaboratoryEntryDomainService
{
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask<byte> ReadRemainingEntriesAtAsync(CharacterId characterId, DateTimeOffset at, CancellationToken ct);
}

public sealed record MoroLaboratoryDefenseDeadline(DungeonRunId RunId, long RoomVersion, DateTimeOffset At);

public sealed record MoroLaboratoryDefenseResult(bool? Won, int RewardFragments = 0);

public interface IMoroLaboratoryDefenseDomainService
{
    IReadOnlyList<MoroLaboratoryDefenseDeadline> PendingDefenses();
    ValueTask<MoroLaboratoryDefenseResult> FinishAsync(MoroLaboratoryDefenseDeadline deadline,
        IReadOnlyList<SelectedSessionIdentity> recipients, CancellationToken ct);
}
