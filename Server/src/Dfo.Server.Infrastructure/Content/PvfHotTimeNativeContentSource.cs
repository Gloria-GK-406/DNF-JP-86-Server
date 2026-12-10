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
        tables.Value.Length != 0 && tables.Value.All(table => MatchesTable(table, thresholds, experiencePercents, limit));

    private static IReadOnlyList<PvfToken> Read(PvfArchiveProvider provider, string path) =>
        PvfDocument.TryOpen(provider.Archive, path, PvfPreamble.Ignore)?.AtRoot().Sections
            .FirstOrDefault(section => section.Name == HotTimeNativeTable.Section)?.Values ?? [];

    internal static bool MatchesTable(IReadOnlyList<PvfToken> table, IReadOnlyList<int> thresholds,
        IReadOnlyList<int> experiencePercents, int limit)
    {
        const int width = HotTimeNativeTable.Columns;
        if (table.Count != HotTimeNativeTable.Rows * width || !IsInteger(table[0], 0) || !IsInteger(table[1], 0)
            || !IsInteger(table[^width], limit + 1) || !IsInteger(table[^(width - 1)], 0)) return false;
        for (var stage = 0; stage < thresholds.Count; stage++)
        {
            var offset = (stage + 1) * width;
            if (!IsInteger(table[offset], thresholds[stage]) || !IsInteger(table[offset + 1], experiencePercents[stage]))
                return false;
        }
        // The native table supplies progress and its XP label. Rewards and attribute buffs use their own paths.
        return Enumerable.Range(0, HotTimeNativeTable.Rows).All(row =>
            Enumerable.Range(2, width - 2).All(column => IsInteger(table[row * width + column], 0)));
    }

    private static bool IsInteger(PvfToken token, int expected) => token.Kind == PvfTokenKind.Int32 && token.Value == expected;
}
