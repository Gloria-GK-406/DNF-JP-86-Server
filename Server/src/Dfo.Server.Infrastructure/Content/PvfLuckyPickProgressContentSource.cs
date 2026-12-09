using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfLuckyPickProgressContentSource(PvfArchiveProvider provider) : ILuckyPickProgressContentSource
{
    private readonly Lazy<bool> compatible = new(() => provider.IsConfigured
        && PvfDocument.TryOpen(provider.Archive, "event/kingofpickevent.evt") is { } script
        && HasMilestones(script));

    public bool HasRecommendedClearMilestones => compatible.Value;

    private static bool HasMilestones(PvfDocument script)
    {
        var sections = script.Sections.Where(section => section.Name == "[condition reward bonus]").ToArray();
        if (sections is not [{ Values: var rows }] || rows.Count != 2 * LuckyPickActivity.DailyDungeonChanceCap)
            return false;

        for (var i = 0; i < rows.Count; i += 2)
        {
            if (rows[i].Kind != PvfTokenKind.Int32 || rows[i].Value != (i / 2 + 1) * LuckyPickActivity.ClearsPerChance
                || rows[i + 1].Kind != PvfTokenKind.Int32 || rows[i + 1].Value <= 0)
                return false;
        }
        return true;
    }
}
