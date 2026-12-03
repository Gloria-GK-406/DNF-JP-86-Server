using Dfo.Pvf;
using Dfo.Pvf.Container;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfFourDayChallengeDefinitionSource(PvfArchiveProvider provider) : IFourDayChallengeDefinitionSource
{
    private const string Path = "event/pcroomchoiceandfocusevent.evt";

    public ValueTask<FourDayChallengeReward[]> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        PvfArchive archive;
        try { archive = provider.Archive; }
        catch (PvfFormatException error) { throw new InvalidDataException($"{Path}: PVF 无法读取。", error); }

        var values = PvfDocument.Open(archive, Path).Sections.Where(s => s.Name == "[choice mission info]")
            .SelectMany(s => PvfField.Int32List(s.Name).Decode(archive, s.Values, Path)).ToArray();
        if (values.Length != 55)
            throw new InvalidDataException($"{Path}: expected eleven five-field choice rewards.");
        var rewards = values.Chunk(5).Select(row => new FourDayChallengeReward(
            checked((byte)row[0]), (FourDayChallengeKind)row[1], row[2], row[3], row[4])).ToArray();
        return ValueTask.FromResult(rewards);
    }
}
