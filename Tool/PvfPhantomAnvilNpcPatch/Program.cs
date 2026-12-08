using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args is not [var source, var output])
{
    Console.Error.WriteLine("Usage: PvfPhantomAnvilNpcPatch <source.pvf> <new.pvf>");
    return 2;
}
if (File.Exists(output)) throw new IOException("The output must be a new PVF file.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string listPath = "npc/npc.lst";
const string npcScript = "event_npc_illusion.npc";
using var patch = new Engine(source);
var list = patch.Read(listPath);
if (list.Count % 2 != 0 || list.Chunk(2).Any(row => row[0] == Sym.Int(367)
    || row[1].Text.Equals(npcScript, StringComparison.OrdinalIgnoreCase)))
    throw new InvalidDataException("Phantom anvil NPC is already registered or the index is malformed.");

var npc = patch.Read("npc/" + npcScript);
var role = npc.FindIndex(token => token.IsString && token.Text == "[item shop]");
if (role < 0 || role + 1 >= npc.Count || npc[role + 1] != Sym.Int(127))
    throw new InvalidDataException("Unexpected phantom shop role.");
npc.RemoveRange(role, 2);
patch.Replace("npc/" + npcScript, npc, "Keep the phantom upgrade role and defer the gated exchange shop");
list.Add(Sym.Int(367));
list.Add(patch.Str(PvfTokenKind.QuotedString, npcScript));
patch.Replace(listPath, list, "Index NPC 367 for dynamic placement");

const string minimapPath = "region/minimap/arad.mm";
var minimap = patch.Read(minimapPath);
if (Enumerable.Range(0, minimap.Count - 1).Any(index => minimap[index].Text == "[npc]" && minimap[index + 1] == Sym.Int(367)))
    throw new InvalidDataException("Phantom anvil already has a minimap destination.");
var town = Enumerable.Range(0, minimap.Count - 2).Single(index => SectionAt(index, "[town]", 2));
var townEnd = minimap.FindIndex(town + 1, token => token.Text == "[/town]");
if (townEnd < 0) throw new InvalidDataException("Underfoot minimap town has no closing marker.");
var area = Enumerable.Range(town + 3, townEnd - town - 3).Single(index => SectionAt(index, "[area]", 2));
var areaEnd = minimap.FindIndex(area + 1, townEnd - area - 1, token => token.Text == "[/area]");
if (areaEnd < 0) throw new InvalidDataException("Underfoot event plaza minimap area has no closing marker.");
var npcTag = minimap.First(token => token.Text == "[npc]");
minimap.InsertRange(areaEnd, [npcTag, Sym.Int(367), Sym.Int(2440), Sym.Int(260)]);
patch.Replace(minimapPath, minimap, "Register the anvil destination for the native NPC potion");
patch.Write(output);
return 0;

bool SectionAt(int index, string tag, int id) =>
    minimap[index].Text == tag && minimap[index + 1].Text == "[index]" && minimap[index + 2] == Sym.Int(id);
