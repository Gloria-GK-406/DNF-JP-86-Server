using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed record GrowthSupportPlacementTestOptions(int DungeonId, int MapId, int X, int Y);

internal sealed class GrowthSupportCapsulePlacementRule(
    GrowthSupportPlacementTestOptions options,
    IEventPersistence events,
    IEventPeriodRuleService periods) : IDungeonPlacementRule
{
    private const int CapsuleObject = 54526;

    public string Owner => "growth-support.capsule-baby";

    public async ValueTask<long?> ActiveRevisionAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        var configuration = await events.ConfigurationAsync(GrowthSupportEvent.Definition.EventId, cancellationToken)
            .ConfigureAwait(false);
        return periods.IsActive(configuration, at) ? configuration!.Revision : null;
    }

    public ValueTask<IReadOnlyList<DungeonPlacement>> PlanAsync(
        DungeonPlacementContext context, CancellationToken cancellationToken)
    {
        var layout = context.Layout;
        if (layout.DungeonId != options.DungeonId || layout.Mode.Kind != DungeonRunKind.Ordinary
            || layout.IsPractice || context.Participants.Count != 1)
            return ValueTask.FromResult<IReadOnlyList<DungeonPlacement>>([]);

        var spawn = new DungeonObjectSpawn(layout.StartCell, options.X, options.Y, CapsuleObject,
            Team: 100, SpawnMode: 1, Regenerate: false);
        return ValueTask.FromResult<IReadOnlyList<DungeonPlacement>>(
            [new DungeonPlacement.Breakable(spawn, options.MapId > 0 ? options.MapId : null)]);
    }
}
