using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class HerasTrialRuleService(bool enabled, int midBossPercent, IDungeonRoomActorSource actors,
    IDungeonRoomObjectSource objects)
{
    private static readonly MazeCell MidBoss = new(4, 0);
    private static readonly MazeCell HiddenBoss = new(4, 4);
    private static readonly (MazeCell Cell, int MapId, MazeCell Exit, MazeCell[] Destinations)[] Gates =
    [
        (new(0, 2), 27103, new(0, 3), [new(0, 3), new(1, 3)]),
        (new(1, 2), 27107, new(1, 1), [new(1, 1), new(2, 1), new(3, 3)]),
        (new(3, 2), 27117, new(3, 1), [new(4, 1), new(4, 2)]),
    ];

    public int MazeIndex => enabled ? 1 : 0;

    public async ValueTask<DungeonLayout> ApplyAsync(DungeonLayout layout, CancellationToken token)
    {
        if (!enabled)
            return layout with { Mode = new DungeonRunMode.Plain(DungeonRunKind.Heras) };
        if (midBossPercent is < 0 or > 100)
            throw new InvalidDataException("HerasTrial:MidBossPercent must be between 0 and 100.");
        if (layout.MazeIndex != 1 || layout.Width != 5 || layout.Height != 5 || layout.Cells.Count != 25
            || layout.StartCell != new MazeCell(0, 0) || layout.BossCell != HiddenBoss)
            throw new InvalidDataException("Heras 5x5 requires the paired trial archive.");

        await RequireActorAsync(MidBoss, 27120, 64932, boss: false).ConfigureAwait(false);
        await RequireActorAsync(HiddenBoss, 27112, 64923, boss: true).ConfigureAwait(false);
        var random = new Random(layout.Seed);
        var gates = ImmutableDictionary.CreateBuilder<MazeCell, HerasTrialGate>();
        foreach (var (cell, mapId, exit, destinations) in Gates)
        {
            if (!layout.Cells[cell].MapCandidates.SequenceEqual([mapId])
                || !layout.CanTraverse(cell, exit)
                || destinations.Any(target => !layout.Cells.ContainsKey(target))
                || !(await objects.GetObjectsAsync(mapId, token).ConfigureAwait(false)).Any(obj =>
                    obj is { Code: 12577, Id.Section: DungeonObjectSection.SpecialPassive }))
                throw new InvalidDataException($"Invalid Heras trial gate at ({cell.X},{cell.Y}).");
            var target = random.Next(100) < midBossPercent ? MidBoss : destinations[random.Next(destinations.Length)];
            var bonus = random.Next(100) switch { < 30 => 40, < 60 => 30, < 90 => 20, _ => 50 };
            gates.Add(cell, new(exit, target, bonus));
        }
        return layout with { Mode = new DungeonRunMode.HerasTrial(new(MidBoss, gates.ToImmutable(), TimeSpan.FromSeconds(60))) };

        async ValueTask RequireActorAsync(MazeCell cell, int mapId, int code, bool boss)
        {
            var room = layout.Cells[cell];
            var bound = boss ? room.BossMapCandidates : room.MapCandidates;
            if (!bound.SequenceEqual([mapId]) ||
                !(await actors.GetDeclarationsAsync(mapId, token).ConfigureAwait(false)).Actors.Any(row =>
                    row.Code == code && row.Source == DungeonActorSpawnSource.Monster && !row.IsDummy))
                throw new InvalidDataException($"Heras trial boss {code} is absent from map {mapId}.");
        }
    }
}
