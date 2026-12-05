using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.World;

internal sealed record ThreeKingdomsRewardPolicy(int NormalCount, int GuildCount);

internal sealed class ThreeKingdomsDungeonRuleService(ThreeKingdomsRewardPolicy rewards)
{
    internal const int DailyEntries = 3;
    internal const int CrestItemId = 490000132;
    internal const int EntranceNpc = 20118;
    internal const int CampNpc = 20119;
    private const int MinimumLevel = 50;
    internal const int NormalRescue = 4115;
    internal const int GuildRescue = 4117;
    internal const int GuildCastle = 4118;
    internal const int GuildCaoCao = 111013;

    internal static IReadOnlyList<int> DungeonIds { get; } = [NormalRescue, 4116, GuildRescue, GuildCastle];

    public bool Supports(int dungeonId) => DungeonIds.Contains(dungeonId);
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

    public int RewardCount(int dungeonId) => IsGuildVariant(dungeonId) ? rewards.GuildCount : rewards.NormalCount;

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

internal sealed class ThreeKingdomsEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    private const string Title = "三国副本";
    // Dedicated PVF visibility key. The old content uses 2285 for both Zhuge Liang and Kronos.
    internal const int NpcVisibilityEventId = 4115;
    public static ManagedEventDefinition Definition { get; } = new(2285, "three-kingdoms-dungeons",
        new(0, "first", false, Title, Title, "50级开放。公会模式可单人挑战，组队时须为同公会。", "", "",
            null, null), SupportsNewSeason: false);

    // The static Seria NPC queries presence of this identity. The client inserts detail-less rows too.
    public EventInfo[] ProjectInfo(EventConfiguration config) =>
        [Definition.DetailedInfo(config, "") with
        {
            EventId = NpcVisibilityEventId, HasDetail = false, StartNotice = "", EndNotice = "",
        }];
}
