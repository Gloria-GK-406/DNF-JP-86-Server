using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.World;

internal sealed record BattleshipGraciaRules(int DailyEntries, int MaterialCount, int FinalCapsuleCount)
{
    public const int Port = 4108;
    public const int EngineRoom = 4110;
    public const int Bridge = 4111;
    public const int ConcealmentDevice = 110035;
    public const int AirborneKirke = 110049;
    public const int Material = 10005064;
    public const int Capsule = 10005124;
    public static bool Supports(int dungeonId) => dungeonId is >= Port and <= Bridge;

    public static bool IsEventGate(TownAreaKey? origin) => origin is { TownId: 2, AreaId: 70 };

    public static BattleshipGraciaRules From(IConfiguration configuration)
    {
        var section = configuration.GetSection("BattleshipGracia");
        var rules = new BattleshipGraciaRules(section.GetValue("DailyEntries", 1),
            section.GetValue("MaterialCount", 1), section.GetValue("FinalCapsuleCount", 1));
        if (rules is not { DailyEntries: >= 1 and <= byte.MaxValue, MaterialCount: >= 0 and <= 1000, FinalCapsuleCount: >= 0 and <= 1000 })
            throw new InvalidDataException("BattleshipGracia requires daily entries 1–255 and reward quantities 0–1000.");
        return rules;
    }

    public ItemDeliveryGrant[] Rewards(int dungeonId)
    {
        List<ItemDeliveryGrant> grants = [];
        if (MaterialCount > 0) grants.Add(new(Material, MaterialCount));
        if (dungeonId == Bridge && FinalCapsuleCount > 0) grants.Add(new(Capsule, FinalCapsuleCount));
        return [.. grants];
    }

    public static DungeonLayout Prepare(DungeonLayout layout, DateOnly day, byte level) => layout with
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
