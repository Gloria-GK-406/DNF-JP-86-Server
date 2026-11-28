using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPaidCareerChangeContentSource(PvfArchiveProvider provider) : IPaidCareerChangeContentSource
{
    private static readonly PvfField<IReadOnlyList<int>> Levels = PvfField.Int32List("[grow up change lv]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> Prices = PvfField.Int32List("[grow up change gold]", optional: true);
    private readonly Lazy<PaidCareerChangeTable?> table = new(() => Read(provider));

    public PaidCareerChangeTable? Table => table.Value;

    private static PaidCareerChangeTable? Read(PvfArchiveProvider provider)
    {
        const string path = "character/growup.etc";
        if (provider.Archive.FindFile(path) < 0) return null;
        var document = PvfDocument.Open(provider.Archive, path).AtRoot();
        if (!document.TryRead(Levels, out var levels) || levels is not [>= 1, <= 86]
            || levels[0] > levels[1] || !document.TryRead(Prices, out var prices)
            || prices.Count == 0 || prices.Any(price => price < 0))
            return null;
        return new(levels[0], levels[1], prices);
    }
}
