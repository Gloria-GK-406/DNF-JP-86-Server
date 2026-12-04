using System.Text;
using Dfo.Pvf.Tokens;
using Dfo.Server.Data.World;
using PvfPackageContentRepair;

if (args.Length is not (2 or 3) || (args.Length == 3 && args[2] != "--quests"))
{
    Console.Error.WriteLine("Usage: PvfRoundTableNpcPatch <source.pvf> <new.pvf> [--quests]");
    return 2;
}

var source = args[0];
var output = args[1];
var quests = args.Length == 3;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string indexPath = "npc/npc.lst";
const string entranceScript = "chn_mage_seria.npc";
const string returnScript = "chn_mage_camelot.npc";
const int entranceId = RoundTableQuestIds.EntranceMerlin;
const int returnId = RoundTableQuestIds.ResearchMerlin;
const int eventId = 10001;

using var patch = new Engine(source);
var index = patch.Read(indexPath);
var entries = index.Chunk(2).ToArray();
if (entries.Any(row => row is not [{ Kind: PvfTokenKind.Int32 }, { Kind: PvfTokenKind.QuotedString }]))
    throw new InvalidDataException("Unexpected npc.lst layout.");
var matchingEntrance = entries.Where(row => row[0] == Sym.Int(entranceId) || Is(row[1], entranceScript)).ToArray();
if (matchingEntrance.Length > 0 && (!quests || matchingEntrance.Length != 1
    || matchingEntrance[0][0] != Sym.Int(entranceId) || !Is(matchingEntrance[0][1], entranceScript)))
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

if (matchingEntrance.Length == 0)
{
    index.Add(Sym.Int(entranceId));
    index.Add(patch.Str(PvfTokenKind.QuotedString, entranceScript));
    patch.Replace(indexPath, index, "Restore the existing Round Table entrance Merlin");
}
if (quests)
    RoundTableQuestContent.Apply(patch);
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
