using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.World;

internal sealed class BattleshipGraciaRuleService
{
    public const int Port = 4108;
    public const int EngineRoom = 4110;
    public const int Bridge = 4111;
    public const int ConcealmentDevice = 110035;
    public const int AirborneKirke = 110049;
    public const int Material = 10005064;
    public const int Capsule = 10005124;
    private readonly int dailyEntries;
    private readonly int materialCount;
    private readonly int finalCapsuleCount;

    public BattleshipGraciaRuleService(IConfiguration configuration)
    {
        var section = configuration.GetSection("BattleshipGracia");
        dailyEntries = section.GetValue("DailyEntries", 1);
        materialCount = section.GetValue("MaterialCount", 1);
        finalCapsuleCount = section.GetValue("FinalCapsuleCount", 1);
        if (dailyEntries is < 1 or > byte.MaxValue || materialCount is < 0 or > 1000 || finalCapsuleCount is < 0 or > 1000)
            throw new InvalidDataException("BattleshipGracia requires daily entries 1–255 and reward quantities 0–1000.");
    }

    internal static ImmutableArray<int> Dungeons { get; } = [..Enumerable.Range(Port, Bridge - Port + 1)];
    public static bool Supports(int dungeonId) => dungeonId is >= Port and <= Bridge;

    public IEnumerable<int> Stages => Enumerable.Range(Port, Bridge - Port + 1);

    public int RemainingEntries(UsageQuotaValue? used) => Math.Max(0, dailyEntries - (used?.UsedCount ?? 0));

    public static bool AcceptsQuota(UsageQuotaKey key, UsageQuotaValue value) =>
        value.LastUsedAt is null && (key.Name.Split('.') switch
        {
            ["entry", "4108" or "4109" or "4110" or "4111"] => key.Day is not null && value.UsedCount is > 0 and <= byte.MaxValue,
            ["reward", "4108" or "4109" or "4110" or "4111"] => key.Day is not null && value.UsedCount == 1,
            ["clear", "4108" or "4109" or "4110" or "4111"] => key.Day is null && value.UsedCount == 1,
            _ => false,
        });

    public DungeonEntryFailure? EntryRefusal(DungeonEntryContext context)
    {
        var intent = context.Facts.Intent;
        if (!Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || intent.SelectionOrigin is not { TownId: 2, AreaId: 70 }
            || intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed)
            || context.Participants.Count is < 1 or > 4)
            return DungeonEntryFailure.MissingPrerequisite;
        return context.Facts.Difficulty == DungeonDifficulty.Normal ? null : DungeonEntryFailure.DifficultyNotUnlocked;
    }

    public UsageQuotaKey? Prerequisite(int dungeonId) =>
        dungeonId > Port ? UsageQuotaKey.BattleshipGraciaClear(dungeonId - 1) : null;

    public DungeonAdmissionOptions Admission(int dungeonId, DateOnly day) => new()
    {
        RequireMinimumLevel = true,
        ConsumesFatigue = false,
        EnforceOrdinaryDifficulty = false,
        Quota = new(UsageQuotaFamily.BattleshipGracia, day, dailyEntries, dungeonId),
    };

    public ItemDeliveryGrant[] Rewards(int dungeonId)
    {
        List<ItemDeliveryGrant> grants = [];
        if (materialCount > 0) grants.Add(new(Material, materialCount));
        if (dungeonId == Bridge && finalCapsuleCount > 0) grants.Add(new(Capsule, finalCapsuleCount));
        return [.. grants];
    }

    public DungeonLayout Prepare(DungeonLayout layout, DateOnly day, byte level) => layout with
    {
        Mode = new DungeonRunMode.BattleshipGracia(day, ForbidsRevival: layout.DungeonId == Bridge),
        ConsumesFatigue = false,
        EntryOnlyFatigue = null,
        FixedMonsterLevel = level,
        RequiredCombatantCodes = layout.DungeonId == Port
            ? layout.RequiredCombatantCodes.Union([ConcealmentDevice, 14990, 14991, 29996])
            : layout.RequiredCombatantCodes,
    };

    public static bool AllowsRoomEntry(DungeonRunState run, MazeCell target) =>
        run.Layout.Mode is not DungeonRunMode.BattleshipGracia || run.Layout.DungeonId != Port
        || target != run.Layout.BossCell || run.Kills.Any(kill => kill.MonsterCode == ConcealmentDevice);

    // The airborne Kirke is the ground generator's scripted companion.
    public static bool MayBlockClear(DungeonLayout layout, int code) =>
        layout.Mode is not DungeonRunMode.BattleshipGracia || layout.DungeonId != EngineRoom || code != AirborneKirke;
}
