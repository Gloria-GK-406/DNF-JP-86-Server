using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfEquipmentSynthesizerDefinitionSource(PvfArchiveProvider provider) : IEquipmentSynthesizerDefinitionSource
{
    private const string RulePath = "etc/bindsphere.etc";
    private readonly Lazy<EquipmentSynthesizerContent> content = new(() => Read(provider.Archive));

    public EquipmentSynthesizerContent Load() => content.Value;

    private static EquipmentSynthesizerContent Read(PvfArchive archive)
    {
        var rules = PvfDocument.Open(archive, RulePath).AtRoot();
        var maximum = rules.Read(PvfField.Int32("[result item usable lv limit]", minimum: 1));
        var levels = rules.Read(PvfField.Int32List("[level dicision]"));
        PvfField.Require(levels.Count > 1 && levels[0] > 0 && levels[0] < levels.Count, RulePath, "missing level offsets");
        var offsets = levels.Skip(1).Take(levels[0]).ToArray();
        PvfField.Require(offsets[0] == 0 && offsets.All(x => x >= 0 && x <= maximum)
            && offsets.SequenceEqual(offsets.Distinct().Order()), RulePath, "invalid level offsets");

        var items = new Dictionary<int, EquipmentSynthesizerTemplate>();
        foreach (var (id, path) in PvfListFile.Paths(archive, "equipment/equipment.lst", prefix: "equipment/"))
            if (ReadTemplate(archive, id, path, maximum) is { } item) items.Add(id, item);
        return new(maximum, offsets[^1], items.ToFrozenDictionary());
    }

    private static EquipmentSynthesizerTemplate? ReadTemplate(PvfArchive archive, int id, string path, int maximum)
    {
        var item = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore)?.AtRoot();
        if (item is null) return null;
        var rarity = item.ReadAll(PvfField.Int32("[rarity]", optional: true)).FirstOrDefault();
        if (rarity is not (2 or 3)) return null;
        var level = item.ReadAll(PvfField.Int32("[minimum level]", optional: true)).FirstOrDefault();
        if (level <= 0 || level > maximum) return null;
        var attach = item.ReadAll(PvfField.String("[attach type]", optional: true)).FirstOrDefault();
        if (Normalize(attach) != "sealing" || item.ReadAll(PvfField.Int32("[random option]", optional: true)).Any(x => x > 0))
            return null;

        var categories = item.ReadAll(PvfField.Strings("[item category]", optional: true)).SelectMany(x => x).Select(Normalize);
        var legacy = categories.Contains("legacy", StringComparer.Ordinal);
        if ((rarity == 2) != legacy) return null;
        var type = item.ReadAll(PvfField.Tokens("[equipment type]", optional: true)).FirstOrDefault()?.FirstOrDefault();
        if (type is not { IsString: true } token) return null;
        var kind = Normalize(archive.ResolveString(token.Value));
        var accessory = kind is "weapon" or "amulet" or "wrist" or "ring" or "support" or "magic stone";
        if (!accessory && (!legacy || kind is not ("coat" or "shoulder" or "pants" or "shoes" or "waist"))) return null;
        var restrictions = item.ReadAll(PvfField.Strings("[impossible contents]", optional: true)).SelectMany(x => x).Select(Normalize);
        if (restrictions.Any(x => x is "compound" or "item compound")) return null;
        var group = Normalize(item.ReadAll(PvfField.String("[item group name]", optional: true)).FirstOrDefault());
        var rate = item.ReadAll(PvfField.Int32("[creation rate]", optional: true)).FirstOrDefault();
        return new(id, rarity, legacy, level, group, rate);
    }

    private static string Normalize(string? value) => (value ?? "").Trim().Trim('[', ']').ToLowerInvariant();
}
