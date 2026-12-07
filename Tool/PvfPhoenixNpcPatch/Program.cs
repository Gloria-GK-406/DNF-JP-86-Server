using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

const int npcId = 20087;
const int activityId = 30542;
const int x = 100;
const int y = 245;
const string npcPath = "npc/chn_phoenix_event.npc";
const string eventTag = "[open visible event]";
if (args is not [var input, var output])
{
    Console.Error.WriteLine("Usage: PvfPhoenixNpcPatch <source.pvf> <new.pvf>");
    return 2;
}
if (File.Exists(output))
    throw new IOException("The destination PVF must be a new file.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(input);
var npc = patch.Read(npcPath);
var gate = npc.FindIndex(token => IsTag(token, eventTag));
if (gate < 0)
{
    npc.AddRange([patch.Tag(eventTag), Sym.Int(activityId)]);
    patch.Replace(npcPath, npc, "Gate the Phoenix NPC by the Phoenix calendar event.");
}
else if (gate + 1 >= npc.Count || npc[gate + 1] is not { Kind: PvfTokenKind.Int32, Value: activityId })
    throw new InvalidDataException("Unexpected Phoenix NPC visibility gate.");

string[] rooms =
[
    "map/common/(r)gate_seria.map",
    "map/common/(f)gate_seria.map",
    "map/town/common/(r)gate_seria.map",
    "map/town/common/(f)gate_seria.map",
];
var facing = patch.Str(PvfTokenKind.QuotedString, "[right]");
foreach (var path in rooms)
{
    var map = patch.Read(path);
    var start = map.FindIndex(token => IsTag(token, "[NPC]"));
    var end = map.FindIndex(token => IsTag(token, "[/NPC]"));
    const int stride = 5;
    if (start < 0 || end <= start || (end - start - 1) % stride != 0)
        throw new InvalidDataException($"Unexpected NPC placements in {path}.");

    var phoenix = -1;
    for (var index = start + 1; index < end; index += stride)
    {
        if (map[index].Kind != PvfTokenKind.Int32 || map[index + 2].Kind != PvfTokenKind.Int32
            || map[index + 3].Kind != PvfTokenKind.Int32)
            throw new InvalidDataException($"Malformed NPC placement in {path}.");
        if (map[index].Value == npcId)
        {
            if (phoenix >= 0) throw new InvalidDataException($"Duplicate Phoenix NPC placement in {path}.");
            phoenix = index;
        }
        else if (Math.Abs((long)map[index + 2].Value - x) < 60 && Math.Abs((long)map[index + 3].Value - y) < 55)
            throw new InvalidDataException($"Phoenix NPC location overlaps an existing NPC in {path}.");
    }

    if (phoenix >= 0)
    {
        if (map[phoenix + 1].Kind == PvfTokenKind.QuotedString) continue;
        if (!IsTag(map[phoenix + 1], "[right]"))
            throw new InvalidDataException($"Unexpected Phoenix NPC facing in {path}.");
        map[phoenix + 1] = facing;
    }
    else
        map.InsertRange(end, [Sym.Int(npcId), facing, Sym.Int(x), Sym.Int(y), Sym.Int(0)]);
    patch.Replace(path, map, "Place the Phoenix NPC in this Seria room variant.");
}
if (patch.Log.Count == 0)
{
    Console.WriteLine("Phoenix NPC visibility and placement already match.");
    return 0;
}
patch.Write(output);
foreach (var detail in patch.Log)
    Console.WriteLine(detail);
return 0;

static bool IsTag(Sym token, string tag) =>
    token.Kind == PvfTokenKind.Identifier && token.Text.Equals(tag, StringComparison.OrdinalIgnoreCase);
