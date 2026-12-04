using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args is not [var source, var output])
{
    Console.Error.WriteLine("Usage: PvfRoundTableNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string indexPath = "npc/npc.lst";
const string entranceScript = "chn_mage_seria.npc";
const string returnScript = "chn_mage_camelot.npc";
const int entranceId = 20158;
const int returnId = 20159;
const int eventId = 10001;

using var patch = new Engine(source);
var index = patch.Read(indexPath);
var entries = index.Chunk(2).ToArray();
if (entries.Any(row => row is not [{ Kind: PvfTokenKind.Int32 }, { Kind: PvfTokenKind.QuotedString }]))
    throw new InvalidDataException("Unexpected npc.lst layout.");
if (entries.Any(row => row[0] == Sym.Int(entranceId) || Is(row[1], entranceScript)))
    throw new InvalidDataException("The entrance Merlin already has an index entry.");

var entrance = patch.Read("npc/" + entranceScript);
var returnNpc = patch.Read("npc/" + returnScript);
var map = patch.Read("map/common/(r)gate_seria.map");
var start = map.FindIndex(token => Is(token, "[npc]"));
var end = start < 0 ? -1 : map.FindIndex(start + 1, token => Is(token, "[/npc]"));
if (end < 0
    || !map.Skip(start + 1).Take(end - start - 1).Chunk(5).Any(row => row.Length == 5
        && row[0] == Sym.Int(entranceId) && Is(row[1], "[left]")
        && row[2] == Sym.Int(582) && row[3] == Sym.Int(160) && row[4] == Sym.Int(0))
    || !Declares(entrance, "[open visible event]", eventId)
    || !Declares(entrance, "[move town]", returnId)
    || !Declares(returnNpc, "[move town]", entranceId)
    || !entries.Any(row => row[0] == Sym.Int(returnId) && Is(row[1], returnScript)))
    throw new InvalidDataException("Input is missing the matching Round Table NPC or map declarations.");

index.Add(Sym.Int(entranceId));
index.Add(patch.Str(PvfTokenKind.QuotedString, entranceScript));
patch.Replace(indexPath, index, "Restore the existing Round Table entrance Merlin");
patch.Write(output);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static bool Is(Sym token, string text) =>
    token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);

static bool Declares(List<Sym> script, string tag, int value)
{
    var index = script.FindIndex(token => Is(token, tag));
    return index >= 0 && index + 1 < script.Count && script[index + 1] == Sym.Int(value);
}
