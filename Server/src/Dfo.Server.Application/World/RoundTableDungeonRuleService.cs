using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record RoundTableRewardPolicy(int NormalSeals, int GuildSeals, int CamlannSeals);
internal sealed record RoundTableAdmissionOptions(bool AllowSoloGuildRoute);

internal sealed class RoundTableDungeonRuleService(RoundTableRewardPolicy rewards, RoundTableAdmissionOptions admission,
    ITownDefinitionSource towns)
{
    internal const byte MinimumLevel = 50;
    internal const int DailyEntries = 1;
    internal const ushort EntryFatigue = 8;
    internal const DungeonDifficulty EntryDifficulty = DungeonDifficulty.Normal;
    internal const int SealItemId = 490002898;
    internal const int ResearchTown = 103;
    internal const int RoundTableHall = 1;

    private const int NormalArena = 4127;
    private const int NormalCamelot = 4128;
    private const int GuildArena = 4124;
    private const int GuildCamelot = 4125;
    private const int Camlann = 4126;
    private const int WestGatekeeper = 110274;
    private const int EastGatekeeper = 110273;

    internal static IReadOnlyList<int> NormalRoute { get; } = [NormalArena, NormalCamelot];
    internal static IReadOnlyList<int> GuildRoute { get; } = [GuildArena, GuildCamelot, Camlann];
    internal static TownNpcPlacement EntranceNpc { get; } = new(2, 0, new(582, 160) { NpcId = RoundTableQuestIds.EntranceMerlin }, FacesLeft: true);

    public bool Supports(int dungeonId) => NormalRoute.Contains(dungeonId) || GuildRoute.Contains(dungeonId);
    private static bool IsGuildRoute(int dungeonId) => GuildRoute.Contains(dungeonId);

    public bool RequiresGuildParty(int dungeonId, int participantCount) =>
        IsGuildRoute(dungeonId) && !(admission.AllowSoloGuildRoute && participantCount == 1);

    public static bool AllowsPartySize(int participantCount, bool requiresGuildParty) =>
        participantCount >= (requiresGuildParty ? 2 : 1) && participantCount <= 4;

    public async ValueTask<bool> CanPlaceEntranceNpcAsync(CancellationToken ct)
    {
        var npcId = EntranceNpc.Position.NpcId;
        var seria = (await towns.GetAsync(EntranceNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EntranceNpc.AreaId);
        if (seria is null || (await towns.GetNpcIdsAsync(seria.MapPath, ct).ConfigureAwait(false)).Contains(npcId))
            return false;

        // An unqualified map lookup only reports IDs shared by both regional variants.
        // A placement in either variant would still duplicate the dynamic NPC.
        return !(await towns.GetNpcIdsAsync("common/(r)gate_seria.map", ct).ConfigureAwait(false)).Contains(npcId)
            && !(await towns.GetNpcIdsAsync("common/(f)gate_seria.map", ct).ConfigureAwait(false)).Contains(npcId);
    }

    public int? Prerequisite(int dungeonId) => dungeonId switch
    {
        NormalCamelot => NormalArena,
        GuildCamelot => GuildArena,
        Camlann => GuildCamelot,
        _ => null,
    };

    public int RewardCount(int dungeonId) => dungeonId == Camlann ? rewards.CamlannSeals
        : IsGuildRoute(dungeonId) ? rewards.GuildSeals : rewards.NormalSeals;

    public static bool IsEventGate(TownAreaKey? origin) => origin is { TownId: ResearchTown, AreaId: RoundTableHall };

    public static bool AllowsTraversal(DungeonLayout layout, IEnumerable<int> kills, MazeCell target) =>
        layout.Mode.Kind != DungeonRunKind.RoundTable || layout.DungeonId != Camlann || target != layout.BossCell
        || (kills.Contains(WestGatekeeper) && kills.Contains(EastGatekeeper));
}

public sealed class RoundTableEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    private const string Title = "圆桌骑士";

    public static ManagedEventDefinition Definition { get; } = new(10001, "round-table-dungeons",
        new(0, "first", false, Title, Title, "50级开放。公会路线需要至少两名同公会队员。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration config) =>
        [new(Definition.EventId, "", "", "", "", "", config.StartsAt!.Value, config.EndsAt!.Value, "") { HasDetail = false }];
}
