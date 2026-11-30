using System.Globalization;
using System.Collections.Immutable;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfItemSocketDefinitionSource(PvfArchiveProvider provider)
    : IItemSocketDefinitionSource, IEmblemDefinitionSource, IContentWarmup
{
    private const string CompoundPath = "etc/emblemcompound.etc";
    private static readonly PvfField<IReadOnlyList<PvfToken>> EquipmentType = PvfField.Tokens("[equipment type]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> StackType = PvfField.Tokens("[stackable type]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> Action = PvfField.Tokens("[action type]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> AvatarTypes = PvfField.Tokens("[avatar type select]", optional: true);
    private static readonly PvfField<IReadOnlyList<PvfToken>> DefaultTypes = PvfField.Tokens("[emblem socket default]", optional: true);
    private static readonly PvfField<int> DefaultCount = PvfField.Int32("[avatar emblem socket num]", optional: true, minimum: 0, maximum: 5);
    private static readonly PvfField<IReadOnlyList<PvfToken>> Expiration = PvfField.Tokens("[expiration date]", optional: true);
    private static readonly PvfField<IReadOnlyList<string>> EmblemTypes = PvfField.Strings("[avatar emblem target type]", optional: true);
    private static readonly PvfField<int> EmblemGrade = PvfField.Int32("[grade]", optional: true, minimum: 1);
    private readonly Lock gate = new();
    private IReadOnlyDictionary<int, string>? equipmentPaths, stackablePaths;
    private Dictionary<string, ImmutableArray<ushort>>? equipmentTypes;
    private readonly Dictionary<int, ItemSocketDefinition?> targets = [];
    private readonly Dictionary<int, SocketDrillDefinition?> drills = [];
    private readonly Dictionary<int, ushort> emblems = [];
    private readonly Dictionary<int, int?> emblemGrades = [];
    private readonly Dictionary<int, int?> collectorGrades = [];
    private readonly Lazy<Dictionary<(int Grade, int Count), int>> compound = new(() => ReadCompound(provider.Archive));
    public string Name => "item-socket-index";

    public ValueTask<int> WarmAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var archive = provider.Archive;
            EquipmentPathsIndex(archive);
            StackablePathsIndex(archive);
            EquipmentTypesIndex(archive);
            return ValueTask.FromResult(equipmentPaths.Count + stackablePaths.Count + equipmentTypes.Count);
        }
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(equipmentPaths))]
    private void EquipmentPathsIndex(Dfo.Pvf.PvfArchive archive)
    {
        equipmentPaths ??= Paths(archive, "equipment");
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(stackablePaths))]
    private void StackablePathsIndex(Dfo.Pvf.PvfArchive archive)
    {
        stackablePaths ??= Paths(archive, "stackable");
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(equipmentTypes))]
    private void EquipmentTypesIndex(Dfo.Pvf.PvfArchive archive)
    {
        equipmentTypes ??= ReadEquipmentTypes(archive);
    }

    public ValueTask<ItemSocketDefinition?> TargetAsync(int id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (targets.TryGetValue(id, out var cached)) return ValueTask.FromResult(cached);
            var archive = provider.Archive;
            EquipmentPathsIndex(archive);
            ItemSocketDefinition? found = null;
            if (equipmentPaths.TryGetValue(id, out var path))
            {
                var document = PvfDocument.Open(archive, path).AtRoot();
                var type = FirstText(archive, document, EquipmentType);
                if (type.EndsWith(" avatar]", StringComparison.Ordinal))
                {
                    var open = document.TryRead(AvatarTypes, out var values) ? ReadTypes(archive, values) : [];
                    var defaults = document.TryRead(DefaultTypes, out values) ? ReadTypes(archive, values) : [];
                    if (document.TryRead(DefaultCount, out var count)) defaults = defaults.Take(count).ToImmutableArray();
                    found = new(true, open, defaults);
                }
                else
                {
                    EquipmentTypesIndex(archive);
                    if (equipmentTypes.TryGetValue(type, out var types)) found = new(false, types, []);
                }
            }
            targets[id] = found;
            return ValueTask.FromResult(found);
        }
    }
    public ValueTask<SocketDrillDefinition?> DrillAsync(int id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (drills.TryGetValue(id, out var cached)) return ValueTask.FromResult(cached);
            var archive = provider.Archive;
            StackablePathsIndex(archive);
            SocketDrillDefinition? found = null;
            if (stackablePaths.TryGetValue(id, out var path))
            {
                var document = PvfDocument.Open(archive, path).AtRoot();
                if (FirstText(archive, document, Action) == "[add avatar socket]") found = new(true);
                // These A21 equipment drills have no action declaration, only [etc]. See protocol 037A.
                else if (id is 2749124 or 10005065 or 490002488 or 490003035
                    && FirstText(archive, document, StackType) == "[etc]") found = new(false);
            }
            if (found is not null && stackablePaths.TryGetValue(id, out var drillPath))
            {
                var document = PvfDocument.Open(archive, drillPath).AtRoot();
                if (document.TryRead(Expiration, out var dates))
                {
                    if (dates.Count != 1) found = null;
                    else if (dates[0].IsString && DateTime.TryParseExact(archive.ResolveString(dates[0].Value),
                        "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        found = found with { ExpiresAt = new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date)).ToUnixTimeSeconds() };
                    else if (dates[0].Kind != PvfTokenKind.Int32 || dates[0].Value != 0) found = null;
                }
            }
            drills[id] = found;
            return ValueTask.FromResult(found);
        }
    }
    public ValueTask<ushort> EmblemTypesAsync(int id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (emblems.TryGetValue(id, out var cached)) return ValueTask.FromResult(cached);
            var archive = provider.Archive;
            StackablePathsIndex(archive);
            ushort result = 0;
            if (stackablePaths.TryGetValue(id, out var path))
            {
                var document = PvfDocument.Open(archive, path).AtRoot();
                if (FirstText(archive, document, StackType) == "[avatar emblem]"
                    && document.TryRead(EmblemTypes, out var values))
                {
                    var types = values.Select(SocketType).ToArray();
                    if (types.All(x => x != 0)) foreach (var value in types) result |= value;
                }
            }
            emblems[id] = result;
            return ValueTask.FromResult(result);
        }
    }

    public int? FindCompoundBooster(int grade, int count) =>
        compound.Value.TryGetValue((grade, count), out var booster) ? booster : null;

    public ValueTask<int?> FindEmblemGradeAsync(int itemId, CancellationToken ct) =>
        ReadStackableMetadataAsync(itemId, emblemGrades, static (archive, item) =>
            FirstText(archive, item, StackType) == "[avatar emblem]" && item.TryRead(EmblemGrade, out var grade)
                ? grade : null, ct);

    public ValueTask<int?> FindCollectorGradeAsync(int itemId, CancellationToken ct) =>
        ReadStackableMetadataAsync(itemId, collectorGrades, static (archive, item) =>
            item.TryRead(Action, out var action)
            && action is [{ IsString: true } type, { Kind: PvfTokenKind.Int32 } grade]
            && archive.ResolveString(type.Value) == "[emblem collector]" && grade.Value > 0
                ? grade.Value : null, ct);

    private ValueTask<int?> ReadStackableMetadataAsync(int id, Dictionary<int, int?> cache,
        Func<PvfArchive, PvfDocument, int?> read, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!cache.TryGetValue(id, out var result))
            {
                var archive = provider.Archive;
                StackablePathsIndex(archive);
                result = stackablePaths.TryGetValue(id, out var path)
                    ? read(archive, PvfDocument.Open(archive, path).AtRoot()) : null;
                cache.Add(id, result);
            }
            return ValueTask.FromResult(result);
        }
    }

    private static Dictionary<(int Grade, int Count), int> ReadCompound(PvfArchive archive)
    {
        if (PvfDocument.TryOpen(archive, CompoundPath) is not { } document) return [];
        var values = document.AtRoot().Read(PvfField.Int32List("[emblem compound info]"));
        var recipes = new Dictionary<(int, int), int>();
        for (var i = 0; i < values.Count;)
        {
            PvfField.Require(i + 1 < values.Count, CompoundPath, "[emblem compound info]", "missing grade or material limit");
            var grade = values[i++];
            var maxCount = values[i++];
            PvfField.Require(grade > 0 && maxCount is >= 2 and <= 5 && maxCount - 1 <= values.Count - i,
                CompoundPath, "[emblem compound info]", "invalid grade or material limit");
            for (var count = 2; count <= maxCount; count++)
            {
                var id = values[i++];
                PvfField.Require(id > 0 && recipes.TryAdd((grade, count), id),
                    CompoundPath, "[emblem compound info]", "invalid or duplicate booster recipe");
            }
        }
        return recipes;
    }
    private static IReadOnlyDictionary<int, string> Paths(PvfArchive archive, string folder) =>
        PvfListFile.Paths(archive, folder + "/" + folder + ".lst", prefix: folder + "/");
    private static string FirstText(PvfArchive archive, PvfDocument document, PvfField<IReadOnlyList<PvfToken>> field) =>
        document.TryRead(field, out var values) && values.Count > 0 && values[0].IsString ? archive.ResolveString(values[0].Value) : "";
    private static ImmutableArray<ushort> ReadTypes(PvfArchive archive, IReadOnlyList<PvfToken> values)
    {
        var types = values.Where(x => x.IsString).Select(x => SocketType(archive.ResolveString(x.Value))).ToImmutableArray();
        return types.Any(x => x == 0) ? [] : types;
    }
    private static Dictionary<string, ImmutableArray<ushort>> ReadEquipmentTypes(PvfArchive archive)
    {
        var result = new Dictionary<string, ImmutableArray<ushort>>(StringComparer.Ordinal);
        string? type = null;
        foreach (var section in PvfDocument.Open(archive, "etc/chn_equipmentsockettypelist.etc").Sections)
        {
            if (section.Name == "[equipment type]") type = section.Values.Count == 1 && section.Values[0].IsString
                ? archive.ResolveString(section.Values[0].Value) : throw new InvalidDataException("Invalid equipment socket type.");
            if (section.Name != "[socket info]") continue;
            var types = ReadTypes(archive, section.Values);
            if (type is null || types.Length is < 1 or > 2 || types.Length != section.Values.Count || !result.TryAdd(type, types))
                throw new InvalidDataException("Invalid equipment socket layout.");
        }
        return result;
    }
    private static ushort SocketType(string value) => value switch
    { "[A socket]" => 1, "[B socket]" => 2, "[C socket]" => 4, "[D socket]" => 8, "[S socket]" => 16, "[M socket]" => 0xFFEF, _ => 0 };
}
