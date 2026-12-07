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
patch.Write(output);
return 0;
