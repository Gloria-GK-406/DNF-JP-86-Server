using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed partial class PvfEquipmentReinforcementDefinitionSource
{
    private static readonly PvfField<IReadOnlyList<PvfToken>> LuckyRarities = PvfField.Tokens("[er_grade]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> LuckySlot = PvfField.Tokens("[er_slot]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> LuckySeal = PvfField.Tokens("[er_seal]", optional: true);
    private readonly Dictionary<int, EquipmentLuckyUpgradeTicket?> luckyTickets = [];
    private IReadOnlyDictionary<EquipmentLuckyUpgradeKind, IReadOnlyDictionary<byte, EquipmentLuckyUpgradeWeights>>? luckyTable;

    public ValueTask<EquipmentLuckyUpgradeTicket?> GetLuckyTicketAsync(int itemId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!luckyTickets.TryGetValue(itemId, out var ticket))
                luckyTickets[itemId] = ticket = ReadLuckyTicket(provider.Archive, itemId);
            return ValueTask.FromResult(ticket);
        }
    }

    private EquipmentLuckyUpgradeTicket? ReadLuckyTicket(PvfArchive archive, int itemId)
    {
        StackablePathsIndex(archive);
        if (!stackablePaths.TryGetValue(itemId, out var relativePath)) return null;
        var path = "stackable/" + relativePath;
        var sections = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore)?.Sections;
        if (sections is null) return null;
        var action = PvfSections.Single(sections, Fields.ActionTypeField, PvfRepeats.AsUndeclared, path);
        if (action?.Values is not { Count: 2 } values || !values[0].IsString
            || archive.ResolveString(values[0].Value) != "[lucky enchant deed]"
            || values[1].Kind != PvfTokenKind.Int32 || values[1].Value is < 0 or > 2)
            return null;
        var index = sections.ToList().IndexOf(action);
        if (index + 1 >= sections.Count || sections[index + 1] is not { Name: "[/action type]", Values.Count: 0 }
            || sections.Any(section => section.Name is "[er_enchant]" or "[reinforcement usable item list]")) return null;
        var rarities = PvfSections.Single(sections, LuckyRarities, PvfRepeats.AsUndeclared, path)?.Values;
        if (rarities is not { Count: > 0 } || rarities.Any(value => value.Kind != PvfTokenKind.Int32 || value.Value is < 0 or > 6)
            || !IsUnrestricted(sections, LuckySlot, path) || !IsUnrestricted(sections, LuckySeal, path)) return null;

        luckyTable ??= ReadLuckyTable(archive);
        var kind = (EquipmentLuckyUpgradeKind)values[1].Value;
        return luckyTable.TryGetValue(kind, out var levels)
            ? new(kind, rarities.Select(value => value.Value).ToArray(), levels) : null;
    }

    private static bool IsUnrestricted(IReadOnlyList<PvfSection> sections, PvfField<IReadOnlyList<PvfToken>> field, string path) =>
        PvfSections.Single(sections, field, PvfRepeats.AsUndeclared, path)?.Values is [{ Kind: PvfTokenKind.Int32, Value: 0 }];

    private static Dictionary<EquipmentLuckyUpgradeKind, IReadOnlyDictionary<byte, EquipmentLuckyUpgradeWeights>> ReadLuckyTable(PvfArchive archive)
    {
        const string path = "etc/chn_lucky_enchant_deed.etc";
        var result = new Dictionary<EquipmentLuckyUpgradeKind, IReadOnlyDictionary<byte, EquipmentLuckyUpgradeWeights>>();
        var sections = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore)?.Sections;
        if (sections is null) return result;
        InvalidDataException Invalid() => new($"PVF '{path}': invalid lucky upgrade group or weight row.");
        var names = new[] { "strengthening", "amplify", "separate" };
        for (var at = 0; at < sections.Count; at += 3)
        {
            if (at + 2 >= sections.Count
                || sections[at] is not { Name: "[lucky enchant deed]", Values: [{ Kind: PvfTokenKind.Int32 } mode] }
                || mode.Value is < 0 or > 2
                || sections[at + 1] is not { Name: "[enchant type]", Values: { Count: > 4 } values }
                || !values[0].IsString || archive.ResolveString(values[0].Value) != names[mode.Value]
                || (values.Count - 1) % 4 != 0
                || sections[at + 2] is not { Name: "[/lucky enchant deed]", Values.Count: 0 }) throw Invalid();
            var kind = (EquipmentLuckyUpgradeKind)mode.Value;
            var levels = new Dictionary<byte, EquipmentLuckyUpgradeWeights>();
            var maxLevel = kind == EquipmentLuckyUpgradeKind.Forging ? 6 : 14;
            for (var row = 1; row < values.Count; row += 4)
            {
                var downgrade = values[row + 1].Value;
                var retain = values[row + 2].Value;
                var increase = values[row + 3].Value;
                if (values[row].Kind != PvfTokenKind.Int32 || values[row].Value != levels.Count
                    || levels.Count > maxLevel || values[row + 1].Kind != PvfTokenKind.Int32
                    || values[row + 2].Kind != PvfTokenKind.Int32 || values[row + 3].Kind != PvfTokenKind.Int32
                    || downgrade is < 0 or > 100 || retain is < 0 or > 100 || increase is < 0 or > 100
                    || downgrade + retain + increase != 100 || (kind == EquipmentLuckyUpgradeKind.Forging || levels.Count == 0) && downgrade != 0)
                    throw Invalid();
                levels.Add((byte)levels.Count, new(downgrade, retain, increase));
            }
            if (!result.TryAdd(kind, levels)) throw Invalid();
        }
        return result;
    }
}
