using System.Text;
using PvfPackageContentRepair;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfJewelryBattleNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

var source = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (File.Exists(output) || source.Equals(output, StringComparison.OrdinalIgnoreCase))
    throw new IOException("Output must be a new PVF file.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(source);
const int cashy = 20208;
var npc = patch.Read("npc/jewelry_battle.npc");
var visibility = npc.FindIndex(token => Is(token, "[open visible event]"));
if (visibility < 0 || visibility + 1 >= npc.Count || npc[visibility + 1] != Sym.Int(2380))
    throw new InvalidDataException("The original Cashy event visibility declaration is missing.");

var changed = false;
foreach (var path in new[]
{
    "map/common/(r)gate_seria.map", "map/common/(f)gate_seria.map",
    "map/town/common/(r)gate_seria.map", "map/town/common/(f)gate_seria.map",
})
{
    var map = patch.Read(path);
    var start = map.FindIndex(token => Is(token, "[npc]"));
    var end = start < 0 ? -1 : map.FindIndex(start + 1, token => Is(token, "[/npc]"));
    if (end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException($"Unexpected NPC list in {path}.");

    var removed = false;
    for (var offset = end - 5; offset > start; offset -= 5)
    {
        if (map[offset] != Sym.Int(cashy))
            continue;
        map.RemoveRange(offset, 5);
        removed = true;
    }
    if (removed)
    {
        patch.Replace(path, map, "Remove only the static Cashy placement before enabling dynamic display");
        changed = true;
    }
}

if (!changed)
    throw new InvalidDataException("The source already has no static Cashy in the four Seria room maps.");
patch.Write(output);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static bool Is(Sym token, string text) =>
    token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);
