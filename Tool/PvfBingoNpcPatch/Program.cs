using System.Text;
using PvfPackageContentRepair;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfBingoNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

const int npcId = 3022;
const int eventId = 106;
const string npcScript = "event_npc_bingo.npc";
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(args[0]);
if (patch.Read("npc/npc.lst").Chunk(2).Count(row =>
        row.Length == 2 && row[0] == Sym.Int(npcId) && Is(row[1], npcScript)) != 1)
    throw new InvalidDataException($"Unexpected index entry for NPC {npcId}.");

var npc = patch.Read("npc/" + npcScript);
var gate = npc.FindIndex(token => Is(token, "[open visible event]"));
if (gate < 0 || gate + 1 >= npc.Count || npc[gate + 1] != Sym.Int(eventId))
    throw new InvalidDataException($"Unexpected visibility condition for NPC {npcId}.");

string[] rooms =
[
    "map/common/(r)gate_seria.map",
    "map/common/(f)gate_seria.map",
    // These regional variants have their own NPC lists instead of importing a shared room.
    "map/town/silvercrown/(f)gate_silvercrown.map",
    "map/town/gent/(f)gate_gent.map",
];
foreach (var path in rooms)
{
    var tokens = patch.Read(path);
    var start = tokens.FindIndex(token => Is(token, "[npc]"));
    var end = start < 0 ? -1 : tokens.FindIndex(start + 1, token => Is(token, "[/npc]"));
    if (start < 0 || end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException($"Unexpected NPC placement layout in {path}.");

    var rows = tokens.GetRange(start + 1, end - start - 1).Chunk(5).ToArray();
    if (rows.Any(row => row[0] == Sym.Int(npcId)))
        throw new InvalidDataException($"Bingo NPC already placed in {path}.");

    // Keep the placement used by the server's dynamic fallback.
    var facing = rows.Select(row => row[1]).FirstOrDefault(token => Is(token, "[left]"))
        ?? throw new InvalidDataException($"Missing left-facing NPC placement in {path}.");
    tokens.InsertRange(end, [Sym.Int(npcId), facing, Sym.Int(330), Sym.Int(245), Sym.Int(0)]);
    patch.Replace(path, tokens, "Place the existing Bingo NPC in the Seria room");
}

patch.Write(args[1]);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static bool Is(Sym token, string text) => token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);
