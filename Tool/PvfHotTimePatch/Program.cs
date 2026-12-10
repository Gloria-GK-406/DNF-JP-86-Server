using System.Text;
using System.Text.Json;
using Dfo.Pvf.Tokens;
using Dfo.Server.Data.Events.Features.HotTime;
using PvfPackageContentRepair;

if (args.Length is not (2 or 3))
{
    Console.Error.WriteLine("Usage: PvfHotTimePatch <source.pvf> <new.pvf> [hot-time-parameters.json]");
    return 2;
}

var source = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (File.Exists(output) || source.Equals(output, StringComparison.OrdinalIgnoreCase))
    throw new IOException("The PVF output must be a new file.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string path = "etc/variousbufflist.etc";
using var patch = new Engine(source);
var entries = patch.Read(path);
var indexes = new HashSet<int>();
for (var i = 0; i < entries.Count - 1; i++)
{
    if (entries[i] is { Kind: PvfTokenKind.Identifier } tag && tag.Text == "[index]")
    {
        if (entries[i + 1] is not { Kind: PvfTokenKind.Int32 } index || !indexes.Add(index.Value))
            throw new InvalidDataException("Unexpected or duplicate Buff index.");
    }
}
if (!indexes.Contains(169) || !indexes.Contains(1079) || entries[^1].Text != "[/index]")
    throw new InvalidDataException("Expected the A21 Buff list and template families.");
if (HotTimeAttributes.Stages.Any(stage => indexes.Contains(stage.BuffId)))
    throw new InvalidDataException("A reserved hot-time Buff ID is already in use.");

for (var i = 0; i < HotTimeAttributes.Stages.Count; i++)
{
    var stage = HotTimeAttributes.Stages[i];
    entries.AddRange([Tag("[index]"), Sym.Int(stage.BuffId), Tag("[system group]"), String("JP86_Hot_Time"),
        Tag("[icon index]"), Sym.Int(206), Tag("[tooltip text]"), String($"疲劳燃烧 · {i + 1} 阶")]);
    Effect(entries, "increase_pure_stat", stage.AllStats, 0);
    if (stage.SkillLevels > 0) Effect(entries, "allskill_levelup", stage.SkillLevels);
    if (stage.CooldownReduction > 0) Effect(entries, "cooltime_compound", -stage.CooldownReduction);
    entries.AddRange([Tag("[overlap]"), Sym.Int(1), Tag("[overlap max]"), Sym.Int(1),
        Tag("[apply type]"), Tag("[type]"), String("expire_time"), Tag("[param]"), Sym.Int(0), Sym.Int(0),
        Tag("[/param]"), Tag("[/apply type]"), Tag("[apply dungeon type]"), String("all"),
        Tag("[/apply dungeon type]"), Tag("[/index]")]);
}
patch.Replace(path, entries, "Append five JP86 hot-time Buff definitions");
if (args.Length == 3)
{
    var settings = JsonSerializer.Deserialize<NativeSettings>(File.ReadAllBytes(args[2]), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (settings is not { Limit: > 0 and < ushort.MaxValue, Stages.Length: HotTimeNativeTable.Rows - 2 }
        || settings.Stages.Any(stage => stage.Threshold <= 0 || stage.Threshold > settings.Limit
            || stage.ExperiencePercent is < 0 or > 1000)
        || settings.Stages.Zip(settings.Stages.Skip(1)).Any(pair => pair.First.Threshold >= pair.Second.Threshold))
        throw new InvalidDataException("Expected five ascending fatigue thresholds, experience percentages and an inclusive limit below 65535.");
    PatchNativeTable(patch, settings);
}
patch.Write(output);
foreach (var line in patch.Log) Console.WriteLine(line);
return 0;

static Sym Tag(string value) => new(PvfTokenKind.Identifier, 0, Narrow: Encoding.UTF8.GetBytes(value));
static Sym String(string value) => new(PvfTokenKind.QuotedString, 0, Narrow: Encoding.UTF8.GetBytes(value));

static void Effect(List<Sym> entries, string name, params int[] values)
{
    entries.AddRange([Tag("[effect]"), Tag("[name]"), String(name), Tag("[param]")]);
    entries.AddRange(values.Select(Sym.Int));
    entries.AddRange([Tag("[/param]"), Tag("[/effect]")]);
}

static void PatchNativeTable(Engine patch, NativeSettings settings)
{
    const int width = HotTimeNativeTable.Columns;
    const int length = HotTimeNativeTable.Rows * width;
    var colors = patch.Read("etc/(f)serverparameter.etc");
    var templateStart = NativeStart(colors);
    var table = Enumerable.Repeat(Sym.Int(0), length).ToArray();
    for (var i = 0; i < settings.Stages.Length; i++)
    {
        var row = (i + 1) * width;
        table[row] = Sym.Int(settings.Stages[i].Threshold);
        table[row + 1] = Sym.Int(settings.Stages[i].ExperiencePercent);
        colors.CopyTo(templateStart + row + 6, table, row + 6, 4);
    }
    table[^width] = Sym.Int(settings.Limit + 1);

    foreach (var path in HotTimeNativeTable.Paths)
    {
        var values = patch.Read(path);
        var start = NativeStart(values);
        values.RemoveRange(start, length);
        values.InsertRange(start, table);
        patch.Replace(path, values, "Align the A21 hot-time visual table with the managed season");
    }

    static int NativeStart(List<Sym> entries)
    {
        var tag = entries.FindIndex(token => token.IsString && token.Text == HotTimeNativeTable.Section);
        if (tag < 0 || tag + length + 1 >= entries.Count || entries[tag + length + 1].Text != HotTimeNativeTable.EndSection)
            throw new InvalidDataException("Expected the seven-row A21 hot-time table.");
        return tag + 1;
    }
}

internal sealed record NativeSettings(int Limit, NativeStage[] Stages);
internal sealed record NativeStage(int Threshold, int ExperiencePercent);
