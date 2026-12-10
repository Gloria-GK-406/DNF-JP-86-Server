using Dfo.Pvf.Schema;
using Dfo.Pvf.Container;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPairPuzzleDefinitionSource(PvfArchiveProvider provider) : IPairPuzzleDefinitionSource
{
    private const string Path = "event/chn_event/chn_puzzleinfo.evt";

    public ValueTask<PairPuzzleDefinition> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return ValueTask.FromResult(Read());
        }
        catch (PvfFormatException failure)
        {
            throw new InvalidDataException($"{Path}: {failure.Message}", failure);
        }
    }

    private PairPuzzleDefinition Read()
    {
        var archive = provider.Archive;
        var sections = PvfDocument.Open(archive, Path).Sections;
        int[][] Read(string tag) => sections.Where(section => section.Name == tag)
            .Select(section => PvfField.Int32List(tag).Decode(archive, section.Values, Path).ToArray()).ToArray();
        var level = Read("[use level]").Single();
        var freeChances = Read("[daily puzzle chance]").Single().Single();
        var rewards = Read("[card reward box]").Single();
        if (level.Length != 2 || rewards.Length == 0 || rewards.Length % 2 != 0)
            throw new InvalidDataException($"{Path}: invalid level range or point rewards.");

        var boards = Read("[puzzle info]").Select(row =>
        {
            if (row.Length != 17) throw new InvalidDataException($"{Path}: expected 16 cards on each board.");
            return new PairPuzzleBoard(checked((byte)row[0]), [.. row.Skip(1).Select(value => checked((byte)value))]);
        }).ToArray();

        return new PairPuzzleDefinition(level[0], level[1], freeChances, boards,
            [.. rewards.Chunk(2).Select(row => new PairPuzzleReward(checked((ushort)row[0]), row[1]))]);
    }
}
