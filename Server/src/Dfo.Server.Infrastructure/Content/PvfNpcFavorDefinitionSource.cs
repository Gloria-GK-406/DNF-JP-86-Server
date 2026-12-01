using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfNpcFavorDefinitionSource(PvfArchiveProvider provider) : INpcFavorDefinitionSource
{
    // Seria has a verified A21 dye menu and operation 1 submission. Other NPCs need equivalent evidence.
    private const int Seria = 2;
    private static readonly PvfField<int> MinimumLevel = PvfField.Int32("[favor condition level]", optional: true);
    private static readonly PvfField<int> GiftCount = PvfField.Int32("[favor gift item count]", optional: true);
    private static readonly PvfField<int> GiftLimit = PvfField.Int32("[favor gift limit]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> PointUp = PvfField.Int32List("[favor level point up]", optional: true);
    private static readonly PvfField<IReadOnlyList<int>> LevelPoints = PvfField.Int32List("[favor level point]", optional: true);
    private static readonly PvfField<int> Sharing = PvfField.Int32("[favor sharing]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> ColorMap = PvfField.Tokens("[npc color map]", optional: true);
    private readonly Lazy<NpcFavorGiftContent?> content = new(() => provider.IsConfigured ? Read(provider.Archive) : null);

    public NpcFavorGiftContent? Gifts() => content.Value;

    private static NpcFavorGiftContent? Read(PvfArchive archive)
    {
        const string systemPath = "etc/npcfavorsystem.etc";
        if (PvfDocument.TryOpen(archive, systemPath, PvfPreamble.Ignore) is not { } system)
            return null;
        var level = PvfSections.SingleInt32(archive, system.Sections, MinimumLevel, PvfRepeats.AsUndeclared, systemPath);
        var count = PvfSections.SingleInt32(archive, system.Sections, GiftCount, PvfRepeats.AsUndeclared, systemPath);
        var limit = PvfSections.SingleInt32(archive, system.Sections, GiftLimit, PvfRepeats.AsUndeclared, systemPath);
        var rows = ReadIntegers(archive, system.Sections, PointUp, systemPath);
        if (level is not (> 0 and <= byte.MaxValue) || count is not > 0 || limit is not (> 0 and <= byte.MaxValue)
            || rows is null || rows.Count == 0 || rows.Count % 3 != 0)
            return null;

        var gifts = new Dictionary<int, NpcGiftPointRange>();
        for (var i = 0; i < rows.Count; i += 3)
        {
            var (item, minimum, maximum) = (rows[i], rows[i + 1], rows[i + 2]);
            if (item <= 0 || minimum <= 0 || maximum < minimum || maximum > ushort.MaxValue
                || !gifts.TryAdd(item, new(minimum, maximum)))
                return null;
        }

        var caps = new Dictionary<int, int>();
        var sharing = new Dictionary<int, int>();
        var dyeUnlockPoints = new Dictionary<int, int>();
        foreach (var (id, relative) in PvfListFile.Paths(archive, "npc/npc.lst"))
        {
            var path = "npc/" + relative;
            var npc = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore);
            if (id <= 0 || npc is null) continue;
            var modern = npc.Sections.SkipWhile(section => section.Name != "[favorable relationship 2]")
                .Skip(1).TakeWhile(section => section.Name != "[/favorable relationship 2]").ToArray();
            var points = ReadIntegers(archive, modern, LevelPoints, path);
            if (points is [> 0, var middle, var maximum] && points[0] < middle && middle < maximum)
            {
                caps.Add(id, maximum);
                if (id == Seria)
                    dyeUnlockPoints.Add(id, middle);
            }
            else if (PvfSections.SingleInt32(archive, npc.Sections, Sharing, PvfRepeats.AsUndeclared, path) is > 0 and var target)
                sharing.Add(id, target);
        }
        return new(level.Value, count.Value, (byte)limit.Value, gifts, caps,
            sharing.Where(pair => caps.ContainsKey(pair.Value)).ToDictionary())
        {
            DyeUnlockPoints = dyeUnlockPoints,
            DyePaletteIds = ReadPaletteIds(PvfSections.Single(system.Sections, ColorMap, PvfRepeats.AsUndeclared, systemPath)?.Values),
        };
    }

    private static IReadOnlySet<byte> ReadPaletteIds(IReadOnlyList<PvfToken>? rows)
    {
        // Each A21 palette row ends in a quoted string, including rows with no label.
        const int rowSize = 5;
        var palette = new HashSet<byte>();
        if (rows is null || rows.Count % rowSize != 0)
            return palette;

        for (var i = 0; i < rows.Count; i += rowSize)
        {
            if (rows[i + 4].Kind != PvfTokenKind.QuotedString
                || !IsByte(rows[i]) || !IsByte(rows[i + 1]) || !IsByte(rows[i + 2]) || !IsByte(rows[i + 3])
                || !palette.Add((byte)rows[i].Value))
            {
                palette.Clear();
                break;
            }
        }
        return palette;
    }

    private static bool IsByte(PvfToken token) => token.Kind == PvfTokenKind.Int32 && token.Value is >= 0 and <= byte.MaxValue;

    private static IReadOnlyList<int>? ReadIntegers(PvfArchive archive, IReadOnlyList<PvfSection> sections,
        PvfField<IReadOnlyList<int>> field, string path)
    {
        return PvfSections.Single(sections, field, PvfRepeats.AsUndeclared, path) is { Values: var values }
            && values.All(token => token.Kind == PvfTokenKind.Int32)
            ? field.Decode(archive, values, path)
            : null;
    }
}
