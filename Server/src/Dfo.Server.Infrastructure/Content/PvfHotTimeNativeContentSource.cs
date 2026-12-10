using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Data.Events.Features.HotTime;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfHotTimeNativeContentSource(PvfArchiveProvider provider) : IHotTimeNativeContentSource
{
    private readonly Lazy<IReadOnlyList<PvfToken>[]> tables = new(() => provider.IsConfigured
        ? HotTimeNativeTable.Paths.Select(path => Read(provider, path)).ToArray()
        : []);

    public bool Matches(IReadOnlyList<int> thresholds, IReadOnlyList<int> experiencePercents, int limit) =>
        tables.Value.Length != 0 && tables.Value.All(table => Matches(table, thresholds, experiencePercents, limit));

    private static IReadOnlyList<PvfToken> Read(PvfArchiveProvider provider, string path) =>
        PvfDocument.TryOpen(provider.Archive, path, PvfPreamble.Ignore)?.AtRoot().Sections
            .FirstOrDefault(section => section.Name == HotTimeNativeTable.Section)?.Values ?? [];

    private static bool Matches(IReadOnlyList<PvfToken> table, IReadOnlyList<int> thresholds,
        IReadOnlyList<int> experiencePercents, int limit)
    {
        const int width = HotTimeNativeTable.Columns;
        if (table.Count != HotTimeNativeTable.Rows * width || !IsInteger(table[0], 0)
            || !IsInteger(table[^width], limit + 1)) return false;
        for (var stage = 0; stage < thresholds.Count; stage++)
        {
            var offset = (stage + 1) * width;
            if (!IsInteger(table[offset], thresholds[stage]) || !IsInteger(table[offset + 1], experiencePercents[stage]))
                return false;
        }
        // The server owns fatigue recovery and the optional Buff owns local stats. The table is only for display.
        return Enumerable.Range(0, HotTimeNativeTable.Rows).All(row =>
            Enumerable.Range(2, 4).All(column => table[row * width + column].Value == 0));
    }

    private static bool IsInteger(PvfToken token, int expected) => token.Kind == PvfTokenKind.Int32 && token.Value == expected;
}
