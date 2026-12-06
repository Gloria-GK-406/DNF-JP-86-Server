using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfLuckyBalloonNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(args[0]);
var index = patch.Read("npc/npc.lst").Chunk(2).ToArray();
CheckNpc(20175, "chn_event_160616_8th_lucky_balloon.npc", 2356);
CheckNpc(20176, "chn_event_160616_sweety_8th_with_dnf.npc", 10002);

foreach (var map in new[] { "map/common/(r)gate_seria.map", "map/common/(f)gate_seria.map" })
{
    var tokens = patch.Read(map);
    var start = tokens.FindIndex(token => Is(token, "[npc]"));
    var end = start < 0 ? -1 : tokens.FindIndex(start + 1, token => Is(token, "[/npc]"));
    if (start < 0 || end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException($"Unexpected NPC placement layout in {map}.");

    var rows = tokens.GetRange(start + 1, end - start - 1).Chunk(5);
    if (rows.Any(row => row[0] == Sym.Int(20175) || row[0] == Sym.Int(20176)))
        throw new InvalidDataException($"Lucky Balloon NPC already placed in {map}.");

    var left = patch.Str(PvfTokenKind.QuotedString, "[left]");
    var right = patch.Str(PvfTokenKind.QuotedString, "[right]");
    tokens.InsertRange(end,
    [
        Sym.Int(20175), left, Sym.Int(710), Sym.Int(300), Sym.Int(0),
        Sym.Int(20176), right, Sym.Int(365), Sym.Int(290), Sym.Int(0),
    ]);
    patch.Replace(map, tokens, "Place the two existing Lucky Balloon NPCs in the Seria room");
}

patch.Write(args[1]);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

void CheckNpc(int npcId, string script, int eventId)
{
    if (index.Count(row => row.Length == 2 && row[0] == Sym.Int(npcId) && Is(row[1], script)) != 1)
        throw new InvalidDataException($"Unexpected index entry for NPC {npcId}.");

    var tokens = patch.Read("npc/" + script);
    var gate = tokens.FindIndex(token => Is(token, "[open visible event]"));
    if (gate < 0 || gate + 1 >= tokens.Count || tokens[gate + 1] != Sym.Int(eventId))
        throw new InvalidDataException($"Unexpected visibility condition for NPC {npcId}.");
}

static bool Is(Sym token, string text) =>
    token.IsString && token.Text.Equals(text, StringComparison.OrdinalIgnoreCase);
