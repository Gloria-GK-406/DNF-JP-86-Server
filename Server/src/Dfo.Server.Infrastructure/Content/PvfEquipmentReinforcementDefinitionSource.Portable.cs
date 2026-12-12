using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Infrastructure.Content;

internal sealed partial class PvfEquipmentReinforcementDefinitionSource
{
    internal static readonly PvfField<IReadOnlyList<PvfToken>> PortableItemLevels = PvfField.Tokens("[check usable itemlevel]", optional: true);
    private readonly Dictionary<int, EquipmentPortableUpgradeTool?> portableTools = [];

    public ValueTask<EquipmentPortableUpgradeTool?> GetPortableToolAsync(int itemId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // These are the two Success Omen tools matched to the A21 request and the confirmed usage cost.
        if (itemId is not (10007838 or 10007839)) return ValueTask.FromResult<EquipmentPortableUpgradeTool?>(null);
        lock (gate)
        {
            if (!portableTools.TryGetValue(itemId, out var tool))
                portableTools[itemId] = tool = ReadPortableTool(provider.Archive, itemId);
            return ValueTask.FromResult(tool);
        }
    }

    private EquipmentPortableUpgradeTool? ReadPortableTool(PvfArchive archive, int itemId)
    {
        StackablePathsIndex(archive);
        if (!stackablePaths.TryGetValue(itemId, out var relativePath)) return null;
        var path = "stackable/" + relativePath;
        var sections = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore)?.Sections;
        if (sections is null) return null;
        var action = PvfSections.Single(sections, Fields.ActionTypeField, PvfRepeats.AsUndeclared, path);
        if (action?.Values is not { Count: 4 } values || !TryName(archive, values[0], out var actionName)
            || !TryInt(values[1], out var minimumUpgrade) || minimumUpgrade is < 0 or > 30
            || !TryInt(values[2], out var maximumUpgrade) || maximumUpgrade < minimumUpgrade || maximumUpgrade > 30
            || !TryInt(values[3], out var bonus) || bonus is < 0 or > 100_000) return null;
        var index = sections.ToList().IndexOf(action);
        if (index + 1 >= sections.Count || sections[index + 1] is not { Name: "[/action type]", Values.Count: 0 })
            return null;
        if (PvfSections.Single(sections, PortableItemLevels, PvfRepeats.AsUndeclared, path)?.Values is not { Count: 2 } levels
            || !TryInt(levels[0], out var minimumEquipment) || minimumEquipment < 1
            || !TryInt(levels[1], out var maximumEquipment) || maximumEquipment < minimumEquipment) return null;
        return (itemId, actionName) switch
        {
            (10007838, "new portable upgrade") => new(itemId, EquipmentUpgradeKind.Reinforcement,
                minimumUpgrade, maximumUpgrade, minimumEquipment, maximumEquipment, bonus),
            (10007839, "new portable amplify") => new(itemId, EquipmentUpgradeKind.Amplification,
                minimumUpgrade, maximumUpgrade, minimumEquipment, maximumEquipment, bonus),
            _ => null,
        };
    }
}
