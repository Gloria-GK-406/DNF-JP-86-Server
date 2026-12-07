using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Tests.World;

public sealed class DungeonPlacementDomainServiceTests
{
    [Fact]
    public async Task A_first_visit_uses_the_selected_map_and_current_registration()
    {
        var start = new MazeCell(0, 0);
        var target = new MazeCell(1, 0);
        var placement = new DungeonPlacement.Breakable(new(target, 420, 245, 54526, 100, 1, false), MapId: 11);
        var rule = new Rule(placement);
        var service = new DungeonPlacementDomainService([rule], TimeProvider.System);
        var layout = new DungeonLayout(144, 0, 2, 1, start, target, 10, 7,
            new Dictionary<MazeCell, DungeonCellDefinition>
            {
                [start] = DungeonCellDefinition.Fixed(10),
                [target] = new(DungeonPathDirection.All, [11, 12], []),
            });
        var at = DateTimeOffset.UtcNow;
        var planContext = new DungeonPlacementContext(layout, [], at);
        var plan = await service.PlanAsync(planContext, default);
        var visit = new DungeonCellCreationContext(DungeonRunId.New(), layout with { Placements = plan },
            target, 11, DungeonDifficulty.Normal, at, []);

        Assert.Same(placement, Assert.Single(await service.ForCellAsync(visit, default)));
        Assert.Empty(await service.ForCellAsync(visit with { MapId = 12 }, default));
        Assert.Empty(await service.ForCellAsync(visit with { Cell = start }, default));

        rule.Revision = null;
        Assert.Empty(await service.ForCellAsync(visit, default));
        rule.Revision = 2;
        Assert.Empty(await service.ForCellAsync(visit, default));
        Assert.True(service.Unregister(rule.Owner));
        Assert.Empty(await service.PlanAsync(planContext, default));

        rule.Revision = 1;
        service.Register(rule);
        Assert.Empty(await service.ForCellAsync(visit, default));
        var nextPlan = await service.PlanAsync(planContext, default);
        Assert.Same(placement, Assert.Single(await service.ForCellAsync(
            visit with { Layout = layout with { Placements = nextPlan } }, default)));
    }

    private sealed class Rule(DungeonPlacement placement) : IDungeonPlacementRule
    {
        public string Owner => "test.placement";
        public long? Revision { get; set; } = 1;

        public ValueTask<long?> ActiveRevisionAsync(DateTimeOffset at, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Revision);

        public ValueTask<IReadOnlyList<DungeonPlacement>> PlanAsync(
            DungeonPlacementContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<DungeonPlacement>>([placement]);
    }
}
