using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args is not [var source, var output])
{
    Console.Error.WriteLine("Usage: PvfMahjongNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const int npcId = 20066;
const int eventId = 2248;
const int windowEventId = 458;
const int shopId = 1236;
const string npcName = "chn_mahjong.npc";
const string npcPath = "npc/" + npcName;
const string indexPath = "npc/npc.lst";
using var patch = new Engine(source);
var npc = patch.Read(npcPath);
var map = patch.Read("map/town/underfoot/underfoot_event.map");
var shop = patch.Read("itemshop/event_npc_majhong.shp");
var shopList = patch.Read("itemshop/itemshop.lst");
var mapStart = map.FindIndex(token => Is(token, "[npc]"));
var mapEnd = mapStart < 0 ? -1 : map.FindIndex(mapStart + 1, token => Is(token, "[/npc]"));
var eventOpen = npc.FindIndex(token => Is(token, "[event open]"));
var role = npc.FindIndex(token => Is(token, "[role]"));
if (mapEnd < 0 || (mapEnd - mapStart - 1) % 5 != 0
    || role < 0 || eventOpen <= role || eventOpen + 3 >= npc.Count
    || npc[eventOpen + 1] != Sym.Int(eventId)
    || npc[eventOpen + 2].Kind != PvfTokenKind.Int32 || npc[eventOpen + 3].Kind != PvfTokenKind.Int32
    || !Declares(npc, "[item shop]", shopId)
    || !Declares(shop, "[npc]", npcId)
    || !shopList.Chunk(2).Any(pair => pair.Length == 2 && pair[0] == Sym.Int(shopId) && Is(pair[1], "event_npc_majhong.shp")))
    throw new InvalidDataException("Input is missing the matching Mahjong town, NPC, or shop declarations.");

// A21 read the role, but stopped before the original event declaration in the tail.
var windowBinding = npc.GetRange(eventOpen, 4);
windowBinding[1] = Sym.Int(windowEventId);
npc.RemoveRange(eventOpen, 4);
npc.InsertRange(role, windowBinding);
patch.Replace(npcPath, npc, "Bind the native Participate menu to the Mahjong window before the role");

var list = patch.Read(indexPath);
if (list.Chunk(2).Any(pair => pair is not [{ Kind: PvfTokenKind.Int32 }, { Kind: PvfTokenKind.QuotedString }]))
    throw new InvalidDataException("Unexpected npc.lst layout.");
var existing = list.Chunk(2).Where(pair => pair[0] == Sym.Int(npcId) || Is(pair[1], npcName)).ToArray();
if (existing.Length > 1 || existing.Length == 1 && (existing[0][0] != Sym.Int(npcId) || !Is(existing[0][1], npcName)))
    throw new InvalidDataException("Conflicting Mahjong NPC index entry.");
if (existing.Length == 0)
{
    list.Add(Sym.Int(npcId));
    list.Add(patch.Str(PvfTokenKind.QuotedString, npcName));
    patch.Replace(indexPath, list, "Register the existing Mahjong NPC and shop");
}

var placement = Enumerable.Range(0, (mapEnd - mapStart - 1) / 5)
    .Select(row => mapStart + 1 + row * 5).Where(index => map[index] == Sym.Int(npcId)).ToArray();
if (placement.Length != 1 || !Is(map[placement[0] + 1], "[left]")
    || map[placement[0] + 2] != Sym.Int(1486) || map[placement[0] + 3] != Sym.Int(435)
    || map[placement[0] + 4] != Sym.Int(0))
    throw new InvalidDataException("Expected a single known static Mahjong table placement.");
map.RemoveRange(placement[0], 5);
patch.Replace("map/town/underfoot/underfoot_event.map", map, "Let the activity manage table visibility");
patch.Write(output);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static bool Is(Sym token, string text) => token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);

static bool Declares(List<Sym> script, string tag, int value)
{
    var index = script.FindIndex(token => Is(token, tag));
    return index >= 0 && index + 1 < script.Count && script[index + 1] == Sym.Int(value);
}
