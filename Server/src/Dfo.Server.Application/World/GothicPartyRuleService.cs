using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.World;

internal sealed class GothicPartyRuleService(ITownDefinitionSource towns, IDungeonRoomActorSource actors,
    IDailyResetRuleService daily, GothicPartyRuleService.Settings settings)
{
    public const int DungeonId = 3706;

    private const int TownId = 2;
    private const int AreaId = 65;
    private const int NpcAreaId = 4;
    private const int HallGuideNpcId = 20078;
    internal const int NpcId = 20079;

    private const int Captain = 64846;
    private const int Goblin = 64845;
    private const int Stone = 64852;
    private const int Heart = 10005031;
    internal const int ShopId = 1242;
    private const int DailyEntries = 3;
    private const DungeonDifficulty Difficulty = DungeonDifficulty.Tier2;

    internal sealed record Settings(int OpeningMinutes, int ClearHearts);

    internal static Settings ReadSettings(IConfiguration configuration) => new(
        ReadSetting(configuration, "OpeningMinutes", 10, 60),
        ReadSetting(configuration, "ClearHearts", 3, 100));

    public static TownNpcPlacement EntranceNpc { get; } = new(TownId, NpcAreaId,
        new(1245, 145) { NpcId = NpcId }, FacesLeft: true);

    private const int ApcRoom = 25547;
    private const int WorldMap = 114;

    public async ValueTask<bool> IsCandidateAvailableAsync(CancellationToken ct)
    {
        var town = await towns.GetAsync(TownId, ct).ConfigureAwait(false);
        if (town?.AreaAt(AreaId) is not { Kind: TownAreaKind.DungeonGate, Operand1: WorldMap } hall
            || town.AreaAt(NpcAreaId) is not { } plaza)
            return false;
        var hallMap = await towns.GetMapGeometryAsync(hall.MapPath, ct).ConfigureAwait(false);
        var plazaMap = await towns.GetMapGeometryAsync(plaza.MapPath, ct).ConfigureAwait(false);
        return hallMap?.NpcPositions is { } hallNpcs
            && hallNpcs.Any(pos => pos.NpcId == HallGuideNpcId) && hallNpcs.All(pos => pos.NpcId != NpcId)
            && plazaMap?.NpcPositions is { } plazaNpcs && plazaNpcs.All(pos => pos.NpcId != NpcId)
            && (await actors.GetAsync(ApcRoom, ct).ConfigureAwait(false))
                .Count(actor => actor is { IsHostile: true, Declaration.Source: DungeonActorSpawnSource.AiCharacter }) == 4;
    }

    public static bool AcceptsEntryRequest(DungeonEntryContext context) =>
        context.DungeonId == DungeonId && context.RequestMode == 0 && context.PracticeMode == 0
        && context.MirrorQuestId is null && context.Facts.Intent.Kind == DungeonEntryIntentKind.Interactive
        && context.Participants.Count is >= 1 and <= 4;

    public bool IsInOpeningWindow(DateTimeOffset at) =>
        at.ToOffset(IDailyResetRuleService.BusinessOffset).Minute < settings.OpeningMinutes;

    public static bool AcceptsDifficulty(DungeonDifficulty difficulty) => difficulty == Difficulty;

    public static bool IsHall(CharacterPositionState? position) =>
        position is { TownId: TownId, AreaId: AreaId };

    public static bool UsesActivityShop(int npcId, int shopId) => npcId == NpcId || shopId == ShopId;

    public static bool MatchesShop(int npcId, int shopId, CharacterPositionState? position) =>
        npcId == NpcId && shopId == ShopId && position is { TownId: TownId, AreaId: NpcAreaId };

    public UsageQuotaKey EntryQuotaKey(DateTimeOffset at) => UsageQuotaKey.GothicParty(daily.PeriodDay(at));

    public static GothicPartyQuotaSnapshot QuotaSnapshot(UsageQuotaValue? quota) =>
        new(DungeonId, checked((byte)(DailyEntries - Math.Clamp(quota?.UsedCount ?? 0, 0, DailyEntries))));

    public DungeonAdmissionOptions Admission(DateTimeOffset at) => new()
    {
        RequireMinimumLevel = true,
        EnforceOrdinaryDifficulty = false,
        ConsumesFatigue = false,
        Quota = new(UsageQuotaFamily.GothicParty, daily.PeriodDay(at), DailyEntries),
    };

    public DungeonLayout PrepareLayout(DungeonLayout layout, IReadOnlyList<byte> memberLevels) => layout with
    {
        Mode = new DungeonRunMode.GothicParty(new(Heart, settings.ClearHearts)),
        RequiredCombatantCodes = [Stone],
        ChampionRates = null,
        FixedMonsterLevel = memberLevels.DefaultIfEmpty((byte)0).Max(),
        ConsumesFatigue = false,
    };

    public static ItemDeliveryGrant ClearReward(DungeonRunMode mode) =>
        mode is DungeonRunMode.GothicParty plan ? plan.Reward
            : throw new InvalidOperationException("Gothic Party clear requires an admitted Gothic Party run.");

    public static bool SuppressesGoblinGuards(DungeonLayout layout, MazeCell cell, int? defeatedCode) =>
        layout.Mode is DungeonRunMode.GothicParty && cell == layout.StartCell && defeatedCode == Captain;

    public static bool IsGoblinGuard(int? code) => code == Goblin;

    public static bool AllowsNextRoom(DungeonLayout layout, MazeCell current, MazeCell target, bool currentCleared) =>
        layout.Mode is not DungeonRunMode.GothicParty || (currentCleared && target.X == current.X + 1);

    private static int ReadSetting(IConfiguration configuration, string key, int fallback, int maximum)
    {
        var value = configuration.GetValue($"GothicParty:{key}", fallback);
        return value >= 1 && value <= maximum ? value : throw new ArgumentOutOfRangeException(key);
    }
}
