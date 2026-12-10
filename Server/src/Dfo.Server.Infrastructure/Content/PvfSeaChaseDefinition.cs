using System.Collections.Immutable;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal static class PvfSeaChaseDefinition
{
    public static SeaChasePlan Read(PvfArchive archive, PvfDocument dungeon, MazeDefinition maze)
    {
        MazeCell failure = new(1, 0);
        MazeCell success = new(6, 0);
        var warps = PvfDungeonWarpParser.Read(dungeon.Sections, maze.Width, maze.Height);
        if (maze.StartCandidates.Count != 1
            || !warps.Any(warp => warp.Source == maze.StartCandidates[0] && warp.Target == failure)
            || !warps.Any(warp => warp.Source == maze.StartCandidates[0] && warp.Target == success)
            || !maze.Cells.TryGetValue(failure, out var failureRoom) || failureRoom.MapCandidates.Count != 1
            || !maze.Cells.TryGetValue(success, out var successRoom) || successRoom.MapCandidates.Count != 1)
            throw new InvalidDataException("The Sea Chase maze must declare both opening routes.");

        var revival = dungeon.Sections.SkipWhile(section => section.Name != "[force revival map]")
            .Skip(1).TakeWhile(section => section.Name != "[/force revival map]").ToArray();
        var revive = Values(archive, revival, "[count]") is [1]
            && Values(archive, revival, "[map list]").Intersect(
                [failureRoom.MapCandidates[0], successRoom.MapCandidates[0]]).Count() == 2;

        const string modulePath = "etc/gamemode/specialdungeonmodule.etc";
        var module = PvfDocument.Open(archive, modulePath);
        var chase = module.Sections.SkipWhile(section => section.Name != "[sea chase]")
            .Skip(1).TakeWhile(section => section.Name != "[/sea chase]");
        // The server owns loot probabilities. Buff 53 needs a server drop rule before it can be offered.
        var buffs = Values(archive, chase, "[success buff]").Where(id => id is 51 or 52)
            .Distinct().ToImmutableArray();
        return new(failure, success, buffs, revive);
    }

    private static IReadOnlyList<int> Values(PvfArchive archive, IEnumerable<PvfSection> sections, string tag) =>
        sections.FirstOrDefault(section => section.Name == tag) is { } field
            ? PvfField.Int32List(tag).Decode(archive, field.Values, "Sea Chase")
            : [];
}
