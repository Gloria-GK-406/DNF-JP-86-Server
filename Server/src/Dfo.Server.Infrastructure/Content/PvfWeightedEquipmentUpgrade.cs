using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

/// <summary>The weighted equipment upgrade fields shared by reinforcement and forging tickets.</summary>
internal sealed record PvfWeightedEquipmentUpgrade(IReadOnlyList<EquipmentUpgradeTicketLevel> Levels,
    IReadOnlyList<int> Rarities, int SlotRestriction, int SealRestriction)
{
    private static class Fields
    {
        internal static readonly PvfField<bool> RandomTicket = PvfField.Marker("[enchant random]", optional: true);
        internal static readonly PvfField<bool> CloseRandomTicket = PvfField.Marker("[/enchant random]", optional: true);
        internal static readonly PvfField<IReadOnlyList<int>> RandomRarities = PvfField.Int32List("[er_grade]");
        internal static readonly PvfField<int> RandomSlot = PvfField.Int32("[er_slot]", minimum: 0, maximum: 3);
        internal static readonly PvfField<int> RandomSeal = PvfField.Int32("[er_seal]", minimum: 0, maximum: 2);
        internal static readonly PvfField<IReadOnlyList<int>> RandomLevels = PvfField.Int32List("[er_enchant]");
        internal static readonly PvfField<bool> CloseRandomLevels = PvfField.Marker("[/er_enchant]");
    }

    public static PvfWeightedEquipmentUpgrade? Read(PvfArchive archive,
        IReadOnlyList<PvfSection> sections, string path)
    {
        var open = sections.Select((section, index) => (section, index))
            .Where(value => value.section.Name == Fields.RandomTicket.Name).ToArray();
        if (open.Length == 0) return null;
        InvalidDataException Invalid() => new($"PVF '{path}': malformed [enchant random] restrictions or weighted levels.");
        var close = sections.Select((section, index) => (section, index))
            .Where(value => value.section.Name == Fields.CloseRandomTicket.Name).ToArray();
        if (open.Length != 1 || close.Length != 1 || close[0].index <= open[0].index
            || open[0].section.Values.Count != 0 || close[0].section.Values.Count != 0) throw Invalid();
        var children = sections.Skip(open[0].index + 1).Take(close[0].index - open[0].index - 1).ToArray();
        var rarities = IntList(PvfSections.Single(children, Fields.RandomRarities, PvfRepeats.AsUndeclared, path), 1);
        var slot = OneInt(archive, children, Fields.RandomSlot, path);
        var seal = OneInt(archive, children, Fields.RandomSeal, path);
        var levels = IntList(PvfSections.Single(children, Fields.RandomLevels, PvfRepeats.AsUndeclared, path), 3);
        var levelIndex = Array.FindIndex(children, value => value.Name == Fields.RandomLevels.Name);
        var levelEndIndex = Array.FindIndex(children, value => value.Name == Fields.CloseRandomLevels.Name);
        if (rarities is null || rarities.Any(value => value > 6) || rarities.Distinct().Count() != rarities.Length
            || slot is null || seal is null || levels is null || levels[0] is < 1 or > 32
            || levels.Length != 1 + levels[0] * 2 || levelEndIndex != levelIndex + 1
            || PvfSections.Single(children, Fields.CloseRandomLevels, PvfRepeats.AsUndeclared, path) is not { Values.Count: 0 }) throw Invalid();
        var rows = new List<EquipmentUpgradeTicketLevel>();
        for (var at = 1; at < levels.Length; at += 2)
        {
            if (levels[at] > 31) throw Invalid();
            rows.Add(new((byte)levels[at], levels[at + 1]));
        }
        if (rows.Select(value => value.Level).Distinct().Count() != rows.Count
            || rows.Sum(value => (long)value.Weight) is <= 0 or > int.MaxValue) throw Invalid();
        return new(rows.ToArray(), rarities, slot.Value, seal.Value);
    }

    private static int? OneInt(PvfArchive archive,
        IReadOnlyList<PvfSection> sections, PvfField<int> field, string path)
    {
        var section = PvfSections.Single(sections, field, PvfRepeats.AsUndeclared, path);
        return section is { Values.Count: 1 } && section.Values[0].Kind == PvfTokenKind.Int32
            ? field.Decode(archive, section.Values, path) : null;
    }

    private static int[]? IntList(PvfSection? section, int minimumCount)
    {
        if (section is null || section.Values.Count < minimumCount) return null;
        var values = new int[section.Values.Count];
        for (var index = 0; index < values.Length; index++)
        {
            var token = section.Values[index];
            if (token.Kind != PvfTokenKind.Int32 || token.Value < 0) return null;
            values[index] = token.Value;
        }
        return values;
    }
}
