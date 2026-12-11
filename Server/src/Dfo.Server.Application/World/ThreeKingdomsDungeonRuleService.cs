using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.World;

internal sealed record ThreeKingdomsRewardPolicy(int NormalCount, int GuildCount);

internal sealed class ThreeKingdomsDungeonRuleService(ThreeKingdomsRewardPolicy rewards, IEntryPlacementRuleService placement)
{
    private const int DailyEntries = 3;
    private const int CrestItemId = 490000132;
    internal const int EntranceNpc = 20118;
    internal const int CampNpc = 20119;
    private const int MinimumLevel = 50;
    internal const int NormalRescue = 4115;
    internal const int GuildRescue = 4117;
    internal const int GuildCastle = 4118;
    internal const int GuildCaoCao = 111013;

    internal static IReadOnlyList<int> DungeonIds { get; } = [NormalRescue, 4116, GuildRescue, GuildCastle];

    public bool Supports(int dungeonId) => DungeonIds.Contains(dungeonId);
    /// <summary>The dungeons open together, so the first stands for the activity where no dungeon is being entered.</summary>
    internal static GatedContent Activity { get; } = GatedContent.Dungeon(NormalRescue);
    public bool IsGuildVariant(int dungeonId) => dungeonId is GuildRescue or GuildCastle;
    public int? Prerequisite(int dungeonId) => dungeonId switch
    {
        4116 => NormalRescue,
        GuildCastle => GuildRescue,
        _ => null,
    };

    public bool IsEventGate(TownAreaKey? origin) =>
        origin is { } area && IsCamp(area.TownId, area.AreaId);

    internal static bool IsCamp(int townId, int areaId) => townId == 2 && areaId == 69;

    public static bool RequiresCampAdmission(int sourceTown, int sourceArea, int destinationTown, int destinationArea) =>
        IsCamp(destinationTown, destinationArea) && !IsCamp(sourceTown, sourceArea);

    public static TownCrossingRefusal? RefuseCampEntry(bool fromSeriaRoom, bool eventOpen, int? characterLevel) =>
        fromSeriaRoom && eventOpen && characterLevel >= MinimumLevel ? null : TownCrossingRefusal.ThreeKingdomsCampEntry;

    public bool IsActivityShopNpc(int npcId) => npcId is EntranceNpc or CampNpc;

    public ValueTask<bool> ShopMatchesAreaAsync(int npcId, TownAreaKey area, CancellationToken ct) =>
        npcId == CampNpc
            ? ValueTask.FromResult(IsCamp(area.TownId, area.AreaId))
            : placement.IsSeriaRoomAsync(area.TownId, area.AreaId, ct);

    public DungeonAdmissionOptions AdmissionFor(int dungeonId, DateOnly day) => new()
    {
        RequireMinimumLevel = true,
        ConsumesFatigue = false,
        Quota = new(UsageQuotaFamily.ThreeKingdoms, day, DailyEntries, dungeonId),
    };

    public ItemDeliveryGrant ClearReward(int dungeonId) =>
        new(CrestItemId, IsGuildVariant(dungeonId) ? rewards.GuildCount : rewards.NormalCount);

    public ThreeKingdomsRemainingEntries RemainingEntries(int dungeonId, int used) =>
        new(dungeonId, checked((byte)Math.Max(0, DailyEntries - used)));

    public ThreeKingdomsProgress Progress(IReadOnlySet<int> cleared)
    {
        uint mask = 0;
        foreach (var dungeonId in DungeonIds.Where(cleared.Contains))
            mask |= 1u << (dungeonId - NormalRescue);
        var normal = DungeonIds.TakeWhile(id => !IsGuildVariant(id) && cleared.Contains(id)).Count();
        return new((byte)normal, mask);
    }

    // The guild map puts Cao Cao in the last approach room, before the actual boss cell.
    public static bool AllowsTraversal(DungeonLayout layout, IEnumerable<int> kills, MazeCell target) =>
        layout.Mode.Kind != DungeonRunKind.ThreeKingdoms || layout.DungeonId != GuildCastle
        || target != layout.BossCell || kills.Contains(GuildCaoCao);
}

internal sealed class ThreeKingdomsEntranceEvent : IManagedEventDeclaration
{
    private const string Title = "三国副本";
    // Dedicated PVF visibility key. The old content uses 2285 for both Zhuge Liang and Kronos.
    internal const int NpcVisibilityEventId = 4115;
    public static ManagedEventDefinition Definition { get; } = new(2285, "three-kingdoms-dungeons",
        new(0, "first", false, Title, Title, "50级开放。公会模式可单人挑战，组队时须为同公会。", "", "",
            null, null), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [..ThreeKingdomsDungeonRuleService.DungeonIds] },
        Calendar = [ManagedEventCalendarRow.Marker(NpcVisibilityEventId)],
    };

    // The static Seria NPC queries presence of this identity. The client inserts detail-less rows too.
}
