using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed record GrowthSupportPlacementTestOptions(int DungeonId, int MapId, int X, int Y);

internal sealed class GrowthSupportCapsulePlacementRuleService(GrowthSupportPlacementTestOptions options,
    IEventPeriodRuleService periods)
{
    public long? ActiveRevision(EventConfiguration? configuration, DateTimeOffset at) =>
        configuration is not null && periods.IsActive(configuration, at) ? configuration.Revision : null;

    public bool CanPlan(DungeonLayout layout, int participantCount) =>
        layout.DungeonId == options.DungeonId && layout.Mode.Kind == DungeonRunKind.Ordinary
        && !layout.IsPractice && participantCount == 1;

    public IReadOnlyList<DungeonPlacement> Plan(DungeonLayout layout, int? remaining)
    {
        if (!GrowthSupportRescueRuleService.IsPending(remaining)) return [];

        var spawn = new DungeonObjectSpawn(layout.StartCell, options.X, options.Y, GrowthSupportRescueRuleService.ObjectCode,
            Team: 100, SpawnMode: 1, Regenerate: false);
        return [new DungeonPlacement.Breakable(spawn, options.MapId > 0 ? options.MapId : null)];
    }
}
