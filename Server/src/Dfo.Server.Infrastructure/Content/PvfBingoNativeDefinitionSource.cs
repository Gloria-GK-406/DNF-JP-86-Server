using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfBingoNativeDefinitionSource(PvfArchiveProvider provider) : IBingoNativeDefinitionSource
{
    private const string Path = "event/bingoevent.evt";
    private readonly Lazy<BingoNativeContent?> definition = new(() => Read(provider));

    public ValueTask<BingoNativeContent?> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(definition.Value);
    }

    private static BingoNativeContent? Read(PvfArchiveProvider provider)
    {
        var archive = provider.Archive;
        if (archive.FindFile(Path) < 0) return null;
        var document = PvfDocument.Open(archive, Path);
        var panel = document.Read(PvfField.Int32List("[control panel]"));
        var boards = document.Read(PvfField.Int32List("[board]"));
        var quiz = document.Read(PvfField.Int32List("[quiz value]"));
        const int width = BingoNativeContent.CellCount + 1;
        if (panel.Count == 0 || panel[0] != BingoNativeContent.Width
            || boards.Count != 1 + 31 * width || boards[0] != 31
            || quiz.Count != 1 + 31 * 2 || quiz[0] != 31)
            return null;

        var byKey = new Dictionary<byte, byte[]>();
        var answers = new Dictionary<byte, byte>();
        for (var i = 0; i < 31; i++)
        {
            var start = 1 + i * width;
            var key = boards[start];
            var cells = boards.Skip(start + 1).Take(BingoNativeContent.CellCount).ToArray();
            var quizKey = quiz[1 + i * 2];
            var answer = quiz[2 + i * 2];
            if (key is < 1 or > 31 || quizKey is < 1 or > 31 || answer is < 1 or > 99
                || cells[BingoNativeContent.Center] != 0
                || cells.Where((_, index) => index != BingoNativeContent.Center).Any(cell => cell is < 1 or > 50)
                || !byKey.TryAdd((byte)key, cells.Select(cell => (byte)cell).ToArray())
                || !answers.TryAdd((byte)quizKey, (byte)answer))
                return null;
        }
        return new(byKey, answers);
    }
}
