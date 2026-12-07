using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

/// <summary>Reads A21 separate-upgrade declarations; does not mutate items.</summary>
internal sealed class PvfEquipmentForgingContentSource(PvfArchiveProvider provider)
    : IEquipmentForgingContentSource, Dfo.Server.Abstractions.Content.IContentWarmup
{
    private static class Fields
    {
        internal static readonly PvfField<int> SeparateUpgradeMaxField = PvfField.Int32("[separate upgrade max]", optional: true);
        internal static readonly PvfField<IReadOnlyList<double>> TableField = PvfField.Numbers("[table]", optional: true);
        internal static readonly PvfField<IReadOnlyList<int>> ItemWeightsByGradeField = PvfField.Int32List("[item weights by grade]", optional: true);
        internal static readonly PvfField<IReadOnlyList<double>> ItemWeightsByRarityField = PvfField.Numbers("[item weights by rarity]", optional: true);
        internal static readonly PvfField<IReadOnlyList<PvfToken>> ForgingTicket = PvfField.Tokens("[equipment separate reinforcement ticket]", optional: true);
        internal static readonly PvfField<IReadOnlyList<PvfToken>> ActionType = PvfField.Tokens("[action type]", optional: true);
        internal static readonly PvfField<IReadOnlyList<PvfToken>> TargetLevels = PvfField.Tokens("[check usable itemlevel]", optional: true);
    }

    private readonly Lock gate = new();
    private bool loaded;
    private EquipmentForgingTable? table;
    private IReadOnlyDictionary<int, string>? stackablePaths;
    private readonly Dictionary<int, EquipmentForgingConsumable?> consumables = [];

    public string Name => "equipment-forging";

    public async ValueTask<int> WarmAsync(CancellationToken cancellationToken)
    {
        return await GetAsync(cancellationToken).ConfigureAwait(false) is null ? 0 : 1;
    }

    public ValueTask<EquipmentForgingTable?> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!loaded)
            {
                table = Read(provider.Archive);
                loaded = true;
            }
            return ValueTask.FromResult(table);
        }
    }

    public ValueTask<EquipmentForgingConsumable?> GetConsumableAsync(int itemId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!consumables.TryGetValue(itemId, out var definition))
                consumables[itemId] = definition = ReadConsumable(provider.Archive, itemId);
            return ValueTask.FromResult(definition);
        }
    }

    private EquipmentForgingConsumable? ReadConsumable(PvfArchive archive, int itemId)
    {
        const string stackableIndex = "stackable/stackable.lst";
        if (archive.FindFile(stackableIndex) < 0) return null;
        stackablePaths ??= PvfListFile.Paths(archive, stackableIndex, prefix: "stackable/");
        if (!stackablePaths.TryGetValue(itemId, out var path)
            || PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore) is not { } document)
            return null;

        var sections = document.Sections;
        var ticket = PvfSections.Single(sections, Fields.ForgingTicket, PvfRepeats.AsUndeclared, path);
        var action = PvfSections.Single(sections, Fields.ActionType, PvfRepeats.AsUndeclared, path);
        if (ticket?.Values is { Count: 4 } ticketValues
            && !sections.Any(section => section.Name is "[action type]" or "[enchant random]")
            && Int(ticketValues[0]) is >= 1 and <= byte.MaxValue
            && Int(ticketValues[1]) is >= 0 and <= 100
            && ticketValues[2].IsString && archive.ResolveString(ticketValues[2].Value) == "fixed"
            && Int(ticketValues[3]) == -1)
        {
            var restrictions = sections.Where(section => section.Name is
                "[reinforcement usable item list]" or "[/reinforcement usable item list]").ToArray();
            if (restrictions.Length == 0)
                return new EquipmentForgingConsumable.FixedTicket(ticketValues[0].Value, ticketValues[1].Value);
            if (restrictions is not
                [ { Name: "[reinforcement usable item list]", Values.Count: > 0 } list,
                  { Name: "[/reinforcement usable item list]", Values.Count: 0 } ]
                || list.Values.Any(token => Int(token) is not > 0))
                return null;
            return new EquipmentForgingConsumable.FixedTicket(ticketValues[0].Value, ticketValues[1].Value,
                list.Values.Select(token => token.Value).ToFrozenSet());
        }

        if (action?.Values is not { Count: 1 } actionValues || !actionValues[0].IsString
            || sections.Any(section => section.Name is "[equipment separate reinforcement ticket]" or "[reinforcement usable item list]"))
            return null;
        var at = sections.ToList().IndexOf(action);
        if (at + 1 >= sections.Count || sections[at + 1] is not { Name: "[/action type]", Values.Count: 0 })
            return null;

        var actionName = archive.ResolveString(actionValues[0].Value);
        if (actionName == "[random upgrade separate]"
            && PvfWeightedEquipmentUpgrade.Read(archive, sections, path) is { SlotRestriction: 1 } weighted)
            return new EquipmentForgingConsumable.RandomTicket(weighted.Levels, weighted.Rarities, weighted.SealRestriction);
        if (actionName == "[portable genuine damage upgrade upgrede]"
            && PvfSections.Single(sections, Fields.TargetLevels, PvfRepeats.AsUndeclared, path)?.Values is { Count: 2 } values
            && Int(values[0]) is > 0 and var minimum && Int(values[1]) is int maximum && maximum >= minimum)
            return new EquipmentForgingConsumable.PortableFurnace(minimum, maximum);
        return null;
    }

    private static EquipmentForgingTable? Read(PvfArchive archive)
    {
        var sections = (PvfDocument.TryOpen(archive, "etc/upgrade_separate.etc", PvfPreamble.Ignore)?.Sections ?? []);
        var max = PvfSections.Single(sections, Fields.SeparateUpgradeMaxField, PvfRepeats.AsUndeclared, "equipment");
        var rows = PvfSections.Single(sections, Fields.TableField, PvfRepeats.AsUndeclared, "equipment");
        var grade = PvfSections.Single(sections, Fields.ItemWeightsByGradeField, PvfRepeats.AsUndeclared, "equipment");
        var rarity = PvfSections.Single(sections, Fields.ItemWeightsByRarityField, PvfRepeats.AsUndeclared, "equipment");
        if (max?.Values is not { Count: 1 } || Int(max.Values[0]) is not int maximum
            || maximum is <= 0 or > byte.MaxValue
            || rows is null || rows.Values.Count < maximum * 4 || rows.Values.Count % 4 != 0
            || grade is null || grade.Values.Count == 0 || grade.Values.Count % 3 != 0
            || rarity?.Values is not { Count: 7 }) return null;

        var levels = new List<EquipmentForgingLevel>(rows.Values.Count / 4);
        for (var i = 0; i < rows.Values.Count; i += 4)
        {
            if (Int(rows.Values[i]) is not int first || first < 0
                || Int(rows.Values[i + 1]) is not int second || second < 0
                || Int(rows.Values[i + 2]) is not int weight || weight is < 0 or > 10000
                || Number(rows.Values[i + 3]) is not double factor || !double.IsFinite(factor)
                || factor <= 0) return null;
            levels.Add(new(levels.Count + 1, weight, factor));
        }
        var materials = new Dictionary<int, EquipmentForgingMaterial>();
        for (var i = 0; i < grade.Values.Count; i += 3)
        {
            if (Int(grade.Values[i]) is not int equipmentGrade || equipmentGrade < 0
                || Int(grade.Values[i + 1]) is not int itemId || itemId <= 0
                || Int(grade.Values[i + 2]) is not int baseCount || baseCount <= 0
                || !materials.TryAdd(equipmentGrade, new(itemId, baseCount))) return null;
        }
        var rarityWeights = new List<double>(rarity.Values.Count);
        foreach (var token in rarity.Values)
        {
            if (Number(token) is not double factor || !double.IsFinite(factor)
                || factor <= 0) return null;
            rarityWeights.Add(factor);
        }
        return new(maximum, levels, materials, rarityWeights);
    }

    private static int? Int(PvfToken token) => token.Kind == PvfTokenKind.Int32
        ? token.Value : null;

    private static double? Number(PvfToken token) => token.Kind switch
    {
        PvfTokenKind.Int32 => token.Value,
        PvfTokenKind.Single => BitConverter.Int32BitsToSingle(token.Value),
        _ => null,
    };
}
