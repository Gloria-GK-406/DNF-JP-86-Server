using System.Text;
using Dfo.Pvf.Tokens;
using Dfo.Server.Data.Events.Features.HotTime;
using PvfPackageContentRepair;

if (args is not [var source, var output])
{
    Console.Error.WriteLine("Usage: PvfHotTimePatch <source.pvf> <new.pvf>");
    return 2;
}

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
