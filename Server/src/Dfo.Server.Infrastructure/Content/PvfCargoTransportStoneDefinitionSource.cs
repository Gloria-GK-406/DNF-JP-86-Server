using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfCargoTransportStoneDefinitionSource(PvfArchiveProvider provider)
    : ICargoTransportStoneDefinitionSource
{
    private const string ConfigPath = "etc/cargotransportstone.etc";
    private readonly Lock gate = new();
    private readonly Dictionary<int, CargoTransportStoneDefinition?> stones = [];
    private IReadOnlyDictionary<int, string>? stackables;
    private IReadOnlyDictionary<int, CargoTransportEquipmentRule>? equipmentRules;

    public CargoTransportStoneDefinition? Stone(int itemId)
    {
        lock (gate)
        {
            if (stones.TryGetValue(itemId, out var cached)) return cached;
            var archive = provider.Archive;
            stackables ??= PvfListFile.Paths(archive, "stackable/stackable.lst", prefix: "stackable/");
            var definition = stackables.TryGetValue(itemId, out var path) ? ReadStone(archive, path) : null;
            stones.Add(itemId, definition);
            return definition;
        }
    }

    public CargoTransportEquipmentRule? EquipmentRule(int type)
    {
        lock (gate)
        {
            equipmentRules ??= ReadEquipmentRules(provider.Archive);
            return equipmentRules.GetValueOrDefault(type);
        }
    }

    private static CargoTransportStoneDefinition? ReadStone(PvfArchive archive, string path)
    {
        var document = PvfDocument.TryOpen(archive, path)?.AtRoot();
        if (document is null
            || !document.TryRead(PvfField.Tokens("[action type]", optional: true), out var action)
            || action.Count != 2 || !action[0].IsString || action[1].Kind != PvfTokenKind.Int32 || action[1].Value < 0)
            return null;
        var name = archive.ResolveString(action[0].Value);
        if (name is not ("[cargo transport stone]" or "[creature transport stone]")) return null;
        var rarities = document.Read(PvfField.Int32List("[Rarity possible explain]", optional: true)) ?? [];
        if (rarities.Count != 7 || rarities.Any(value => value is < 0 or > 1)) return null;
        return new(name == "[creature transport stone]", action[1].Value, rarities,
            document.Sections.Any(section => section.Name == "[need material]"));
    }

    private static Dictionary<int, CargoTransportEquipmentRule> ReadEquipmentRules(PvfArchive archive)
    {
        var result = new Dictionary<int, CargoTransportEquipmentRule>();
        var sections = PvfDocument.TryOpen(archive, ConfigPath)?.Sections ?? [];
        for (var index = 0; index < sections.Count; index++)
        {
            if (sections[index].Name != "[stone type]") continue;
            var type = PvfField.Int32("[stone type]").Decode(archive, sections[index].Values, ConfigPath);
            var fields = new Dictionary<string, PvfSection>(StringComparer.Ordinal);
            while (++index < sections.Count && sections[index].Name != "[/stone type]")
            {
                var section = sections[index];
                if (!section.Name.StartsWith("[/", StringComparison.Ordinal)) fields.Add(section.Name, section);
            }
            if (index == sections.Count)
                throw new InvalidDataException($"PVF '{ConfigPath}' has an unclosed stone type {type}.");

            var grade = Integers("[cargo transport stone grade]");
            var weights = Integers("[cargo transport stone rarity weight]");
            if (grade.Count % 2 != 0 || weights.Count % 2 != 0)
                throw new InvalidDataException($"PVF '{ConfigPath}' has incomplete grade or rarity pairs for stone type {type}.");
            result.Add(type, new(
                grade.Chunk(2).Where(pair => pair[0] > 0 && pair[1] > 0).ToDictionary(pair => pair[0], pair => pair[1]),
                Strings("[cargo transport stone enable equip type]").Select(name => name.Trim('[', ']').ToLowerInvariant())
                    .ToHashSet(StringComparer.Ordinal),
                weights.Chunk(2).Where(pair => pair[1] > 0).ToDictionary(pair => pair[0], pair => pair[1]),
                Integers("[cargo transport stone include index]").ToHashSet(),
                Integers("[cargo transport stone except index]").ToHashSet(),
                Strings("[cargo transport stone except etc]").Contains("growthType", StringComparer.OrdinalIgnoreCase)));

            IReadOnlyList<int> Integers(string name) => fields.TryGetValue(name, out var section)
                ? PvfField.Int32List(name).Decode(archive, section.Values, ConfigPath) : [];
            IReadOnlyList<string> Strings(string name) => fields.TryGetValue(name, out var section)
                ? PvfField.Strings(name).Decode(archive, section.Values, ConfigPath) : [];
        }
        return result;
    }
}
