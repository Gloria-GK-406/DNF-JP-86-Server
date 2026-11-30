using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Testing;

namespace Dfo.Server.Protocol.Tests.Game.DungeonEntry;

public sealed class NorthGateStartMapTests
{
    [PvfTheory]
    [InlineData(0, 3, 1, 22435, "0101D8000000F000000033EF0000C800000000000000FF")]
    [InlineData(0, 0, 1, 22428, "00FF")]
    [InlineData(2159, 0, 1, 57350, "0101AF0200004401000033EF0000C800000000000000FF")]
    [InlineData(2161, 0, 1, 57364, "00FF")]
    public async Task Start_map_projects_only_the_vehicle_declared_for_the_selected_maze(
        int questId, byte x, byte y, int mapId, string expectedTail)
    {
        using var provider = new PvfArchiveProvider(new PvfContentOptions());
        var rules = new DungeonStructureRuleService(new PvfDungeonDefinitionSource(provider),
            new PvfDungeonMapDefinitionSource(provider), TestRequired.NoQuests);
        var facts = questId == 0 ? DungeonEntryFacts.None
            : new DungeonEntryFacts(0, [questId], [], DungeonEntryIntent.Directed(88));
        var layout = await rules.ResolveAsync(88, facts, 123, default);
        Assert.NotNull(layout);

        var cell = new MazeCell(x, y);
        Assert.Contains(mapId, layout.Cells[cell].MapCandidates);
        var run = new DungeonRunState(layout, cell, mapId, new HashSet<MazeCell> { cell },
            DateTimeOffset.UnixEpoch, CurrentCellState: DungeonCellSeed.CompleteEmpty(cell, mapId).Snapshot());
        var expected = Convert.FromHexString(expectedTail);

        var first = DungeonEntryPayloadCodec.EncodeStartMap(run, true, [], 1, []);
        Assert.Equal(expected, first[^expected.Length..]);
        var revisit = DungeonEntryPayloadCodec.EncodeStartMap(run, false, [], 1, []);
        Assert.Equal(23, revisit.Length);
        Assert.Equal(new byte[] { 0, 0xFF }, revisit[^2..]);
    }
}
