namespace Dfo.Server.Data.World;

public static class RoundTableQuestIds
{
    public const int Introduction = 8569;
    public const int EntranceMerlin = 20158;
    public const int ResearchMerlin = 20159;
    public const int Arthur = 20166;

    // The introduction ID comes from the PVF prerequisites. The eight adjacent
    // vacant IDs are assigned to this archive's summons in NPC order.
    public static IReadOnlyList<RoundTableSummons> Summons { get; } =
    [
        new(8570, 20160, "lancelot"),
        new(8571, 20161, "tristan"),
        new(8572, 20162, "percival"),
        new(8573, 20163, "loen"),
        new(8574, 20164, "galer"),
        new(8575, 20165, "hidden"),
        new(8576, 20168, "bedivere"),
        new(8577, 20169, "gawain"),
    ];

    public static bool Contains(int questId) => questId == Introduction || Summons.Any(quest => quest.QuestId == questId);
}

public sealed record RoundTableSummons(int QuestId, int NpcId, string ScriptName);
