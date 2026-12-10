using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfFarmContentSource(PvfArchiveProvider provider) : IFarmContentSource
{
    private readonly Lazy<int?> feedSeconds = new(() => ReadFeedSeconds(provider));

    public int? FeedSeconds() => feedSeconds.Value;

    private static int? ReadFeedSeconds(PvfArchiveProvider provider)
    {
        if (!provider.IsConfigured) return null;
        var script = PvfDocument.TryOpen(provider.Archive, "event/farmevent.evt", PvfPreamble.Ignore);
        var sections = script?.Sections.Where(section =>
            section.Name.Equals("[max timegage info]", StringComparison.OrdinalIgnoreCase)).ToArray();
        return sections is [{ Values: [{ Kind: PvfTokenKind.Int32, Value: > 0 and var seconds }] }]
            ? seconds : null;
    }
}
