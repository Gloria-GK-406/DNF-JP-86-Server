namespace Dfo.Server.Data.Events.Features.HotTime;

/// <summary>Content IDs and effects for the optional A21 hot-time PVF entries.</summary>
public readonly record struct HotTimeAttributes(int BuffId, int AllStats, int SkillLevels, int CooldownReduction)
{
    public static IReadOnlyList<HotTimeAttributes> Stages { get; } = Array.AsReadOnly<HotTimeAttributes>(
        [new(29051, 25, 0, 0), new(29052, 50, 0, 0), new(29053, 75, 1, 15),
            new(29054, 100, 1, 30), new(29055, 100, 2, 30)]);
}
