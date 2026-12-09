using System.Text;
using Dfo.Pvf.Tokens;
using Dfo.Server.Data.Events;
using PvfPackageContentRepair;

if (args is not [var input, var output])
{
    Console.Error.WriteLine("Usage: PvfLuckyPickProgressPatch <source.pvf> <new.pvf>");
    return 2;
}

if (File.Exists(output))
    throw new IOException("The destination PVF must be a new file.");

const string path = "event/kingofpickevent.evt";
const string heading = "[condition reward bonus]";
const string ending = "[/condition reward bonus]";
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(input);
var script = patch.Read(path);
var start = FindSingleTag(script, heading);
var end = FindSingleTag(script, ending);
if (start < 0 || end - start - 1 != 2 * LuckyPickActivity.DailyDungeonChanceCap)
    throw new InvalidDataException("Unexpected Lucky Pick milestone section.");

for (var i = 0; i < LuckyPickActivity.DailyDungeonChanceCap; i++)
{
    var row = start + 1 + i * 2;
    if (!script[row].SameAs(Sym.Int((i + 1) * 4)) || !script[row + 1].SameAs(Sym.Int(1)))
        throw new InvalidDataException("The source PVF does not contain the expected four-clear milestone rows.");
    script[row] = Sym.Int((i + 1) * LuckyPickActivity.ClearsPerChance);
}

patch.Replace(path, script, "Align the Lucky Pick panel thresholds with the activity's recommended-clear rule.");
patch.Write(output);

using var verification = new Engine(output);
var result = verification.Read(path);
if (result.Count != script.Count || !result.Zip(script).All(pair => pair.First.SameAs(pair.Second)))
    throw new InvalidDataException("The rewritten event script did not round-trip.");

Console.WriteLine($"Updated {LuckyPickActivity.DailyDungeonChanceCap} Lucky Pick display milestones.");
return 0;

static int FindSingleTag(List<Sym> tokens, string tag) =>
    tokens.Select((token, index) => (token, index))
        .Where(row => row.token.Kind == PvfTokenKind.Identifier && row.token.Text == tag)
        .Select(row => row.index)
        .DefaultIfEmpty(-1)
        .Single();
