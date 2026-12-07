using System.Text;
using PvfPackageContentRepair;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfGrowthSupportNpcPatch <source.pvf> <new.pvf>");
    return 2;
}
if (File.Exists(args[1]))
    throw new IOException("The output must be a new PVF file.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string script = "chn_laborday.npc";
using var patch = new Engine(args[0]);
if (patch.Read("npc/npc.lst").Chunk(2).Count(row => row.Length == 2 && row[0] == Sym.Int(20076) && Is(row[1], script)) != 1)
    throw new InvalidDataException("Unexpected NPC 20076 index entry.");

var path = "npc/" + script;
var tokens = patch.Read(path);
var start = tokens.FindIndex(token => Is(token, "[role]"));
if (start < 0 || start + 5 >= tokens.Count || !Is(tokens[start + 1], "[item shop]")
    || tokens[start + 2] != Sym.Int(1241) || !Is(tokens[start + 3], "[make a wish]")
    || tokens[start + 4] != Sym.Int(0) || !Is(tokens[start + 5], "[/role]"))
    throw new InvalidDataException("Unexpected NPC 20076 role layout.");

tokens.RemoveRange(start, 6);
patch.Replace(path, tokens, "Use the existing field NPC as the growth support marker without its older shop and wish menu");
patch.Write(args[1]);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static bool Is(Sym token, string text) => token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);
