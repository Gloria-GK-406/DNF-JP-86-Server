using Dfo.Pvf.Tokens;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

[Trait("Category", "Unit")]
public sealed class PvfHotTimeNativeContentSourceTests
{
    [Theory]
    [InlineData(10, false)]
    [InlineData(14, true)]
    public void Only_the_live_A21_row_stride_matches_the_managed_season(int width, bool matches)
    {
        int[] thresholds = [1, 2, 3, 4, 8];
        int[] experience = [20, 50, 75, 100, 100];
        var table = Enumerable.Repeat(new PvfToken(PvfTokenKind.Int32, 0), 7 * width).ToArray();
        for (var stage = 0; stage < thresholds.Length; stage++)
        {
            var row = (stage + 1) * width;
            table[row] = new(PvfTokenKind.Int32, thresholds[stage]);
            table[row + 1] = new(PvfTokenKind.Int32, experience[stage]);
        }
        table[^width] = new(PvfTokenKind.Int32, 13);

        Assert.Equal(matches, PvfHotTimeNativeContentSource.MatchesTable(table, thresholds, experience, 12));
        table[width + 13] = new(PvfTokenKind.Int32, 9);
        Assert.False(PvfHotTimeNativeContentSource.MatchesTable(table, thresholds, experience, 12));
    }
}
