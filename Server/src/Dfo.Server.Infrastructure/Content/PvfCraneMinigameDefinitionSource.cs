using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfCraneMinigameDefinitionSource(PvfArchiveProvider provider) : ICraneMinigameDefinitionSource
{
    private readonly Lazy<CraneDefinition> definition = new(() => Parse(
        PvfDocument.TryOpen(provider.Archive, "etc/craneminigameitem.etc", PvfPreamble.Ignore)?.Sections
            ?? throw new InvalidDataException("Missing crane declaration.")));

    public CraneDefinition Read() => definition.Value;

    internal static CraneDefinition Parse(IReadOnlyList<PvfSection> sections)
    {
        if (Int(Field(sections, "[viewcnt]").Values.Single()) != 6)
            throw new InvalidDataException("A21 crane requires six display entries.");
        var material = Field(sections, "[material]").Values;
        var exchange = Field(sections, "[need material]").Values;
        if (material.Count != 2 || Int(material[0]) <= 0 || Int(material[1]) <= 0
            || exchange.Count < 2 || exchange.Count % 2 != 0 || exchange.Count / 2 > byte.MaxValue + 1)
            throw new InvalidDataException("Invalid crane material definition.");
        var costs = exchange.Chunk(2).Select(pair => new NpcShopMaterialCost(Int(pair[0]), Int(pair[1]))).ToArray();
        if (costs.Any(cost => cost.ItemId <= 0 || cost.Count <= 0))
            throw new InvalidDataException("Invalid crane exchange price.");

        var prizes = new List<CranePrize>();
        for (var i = 0; i < sections.Count; i++)
        {
            if (!sections[i].Name.Equals("[item]", StringComparison.OrdinalIgnoreCase)) continue;
            var end = i + 1;
            while (end < sections.Count && !sections[end].Name.Equals("[/item]", StringComparison.OrdinalIgnoreCase)) end++;
            if (end == sections.Count) throw new InvalidDataException("Unterminated crane prize.");
            var fields = sections.Skip(i + 1).Take(end - i - 1).ToArray();
            var item = Int(sections[i].Values.Single());
            var count = Int(Field(fields, "[cnt]").Values.Single());
            var weight = Number(Field(fields, "[viewratio]").Values.Single());
            var chance = Number(Field(fields, "[pickratio]").Values.Single());
            if (item <= 0 || count is <= 0 or > short.MaxValue || !double.IsFinite(weight) || weight < 0
                || !double.IsFinite(chance) || chance is < 0 or > 100)
                throw new InvalidDataException("Invalid crane prize.");
            prizes.Add(new(checked((ushort)prizes.Count), item, (short)count, weight, chance));
            i = end;
        }
        if (prizes.Count(prize => prize.ViewWeight > 0) < 6)
            throw new InvalidDataException("Crane pool cannot fill six slots.");
        return new(Int(material[0]), Int(material[1]), costs, prizes);
    }

    private static PvfSection Field(IEnumerable<PvfSection> sections, string name) =>
        sections.Single(section => section.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static int Int(PvfToken token) => token.Kind == PvfTokenKind.Int32 ? token.Value
        : throw new InvalidDataException("Crane field requires an integer.");

    private static double Number(PvfToken token) => token.Kind == PvfTokenKind.Single ? token.AsSingle() : Int(token);
}
