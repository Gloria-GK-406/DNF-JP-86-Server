using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

// Register the already-present activity scene, without copying or replacing any game assets.
if (args is not [var input, var output])
{
    Console.Error.WriteLine("Usage: PvfSheepFarmNpcPatch <source.pvf> <new.pvf>");
    return 2;
}
if (File.Exists(output)) throw new IOException("The destination PVF must be a new file.");
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(input);
const string gatePath = "npc/event_npc_sheepfarmgate.npc";
const int guideId = 3038, visibilityEventId = 9508;
const string npcIndexPath = "npc/npc.lst";
var npcList = patch.Read(npcIndexPath);
var npcIndex = npcList.Chunk(2).ToArray();
if (npcIndex.Count(row => row.Length == 2 && row[0] == Sym.Int(guideId) && Is(row[1], "event_npc_sheepfarmgate.npc")) != 1)
    throw new InvalidDataException("Unexpected sheep farm guide index entry.");
var gate = patch.Read(gatePath);
var originalGate = gate.ToArray();
var existingRole = gate.FindIndex(token => Is(token, "[role]"));
if (existingRole < 0)
{
    var index = gate.FindIndex(token => Is(token, "[name]"));
    if (index < 0) throw new InvalidDataException("Missing farm entry NPC name.");
    gate.InsertRange(index, [patch.Tag("[role]"), patch.Tag("[enter farm]"), Sym.Int(3036), patch.Tag("[/role]")]);
}
else if (existingRole + 3 >= gate.Count || !Is(gate[existingRole + 1], "[enter farm]")
    || gate[existingRole + 2] != Sym.Int(3036) || !Is(gate[existingRole + 3], "[/role]"))
    throw new InvalidDataException("Unexpected farm gate interaction.");

var visibility = gate.FindIndex(token => Is(token, "[open visible event]"));
if (visibility < 0)
{
    var name = gate.FindIndex(token => Is(token, "[name]"));
    if (name < 0) throw new InvalidDataException("Missing farm entry NPC name.");
    gate.InsertRange(name, [patch.Tag("[open visible event]"), Sym.Int(visibilityEventId)]);
}
else if (visibility + 1 >= gate.Count || gate[visibility + 1] != Sym.Int(visibilityEventId))
    throw new InvalidDataException("Unexpected sheep farm guide visibility condition.");

if (!gate.SequenceEqual(originalGate))
    patch.Replace(gatePath, gate, "Keep the native farm interaction and bind guide visibility to the managed event.");

foreach (var path in new[] { "map/common/(r)gate_seria.map", "map/common/(f)gate_seria.map" })
{
    var room = patch.Read(path);
    var start = room.FindIndex(token => Is(token, "[npc]"));
    var end = start < 0 ? -1 : room.FindIndex(start + 1, token => Is(token, "[/npc]"));
    if (start < 0 || end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException($"Unexpected NPC placement layout in {path}.");
    var rows = room.GetRange(start + 1, end - start - 1).Chunk(5).Where(row => row[0] == Sym.Int(guideId)).ToArray();
    Sym[] placement = [Sym.Int(guideId), patch.Str(PvfTokenKind.QuotedString, "[left]"), Sym.Int(745), Sym.Int(255), Sym.Int(0)];
    if (rows.Length == 0)
    {
        room.InsertRange(end, placement);
        patch.Replace(path, room, "Place the sheep farm guide in the shared Seria room instead of relying on dynamic display.");
    }
    else if (rows.Length != 1 || !rows[0].Zip(placement, (actual, expected) => actual.SameAs(expected)).All(match => match))
        throw new InvalidDataException($"Unexpected sheep farm guide placement in {path}.");
}

const string townsPath = "town/town.lst";
var towns = patch.Read(townsPath);
var entries = towns.Chunk(2).ToArray();
var existingTown = entries.SingleOrDefault(row => row[0] == Sym.Int(23));
if (existingTown is null)
{
    _ = patch.Read("town/event_sheepfarm.twn");
    var insert = Array.FindIndex(entries, row => row[0].Value > 23);
    towns.InsertRange(insert < 0 ? towns.Count : insert * 2, [Sym.Int(23), patch.Str(PvfTokenKind.QuotedString, "event_sheepfarm.twn")]);
    patch.Replace(townsPath, towns, "Register the existing event town for normal server area validation.");
}
else if (existingTown.Length != 2 || !Is(existingTown[1], "event_sheepfarm.twn"))
    throw new InvalidDataException("Town 23 is already assigned to another activity.");
// Limit the mixed-period configuration to the server's candidate's reachable tiers.
const string eventPath = "event/farmevent.evt";
var farm = patch.Read(eventPath);
var originalFarm = farm.ToArray();
KeepRows("[farm info]", "[/farm info]", 2, row => row[0].Value <= 4);
KeepRows("[object gage info]", "[/object gage info]", 2, row => row[0].Value <= 10);
KeepRows("[cost reward info]", "[/cost reward info]", 3, row => row[0].Value <= 900);
var animalStart = farm.FindIndex(token => Is(token, "[farm animal npc index]"));
var animalEnd = farm.FindIndex(animalStart + 1, token => Is(token, "[/farm animal npc index]"));
if (animalStart < 0 || animalEnd <= animalStart + 1) throw new InvalidDataException("Missing farm animal configuration.");
// 3039 is a hard-coded legacy factory case, not the type used by the current native farm.
// Its allocation succeeded, but the farm rejected its downcast and attempted to spawn it again each update.
// Keep the native farm identities and point them at the existing sheep script, without changing any assets.
const int legacySheepNpcId = 3039;
const string sheepScript = "event_npc_sheepfarmsheep.npc";
var nativeAnimalIds = Enumerable.Range(3059, 10).Select(Sym.Int).ToArray();
var existingAnimalIds = farm.GetRange(animalStart + 1, animalEnd - animalStart - 1);
if (!existingAnimalIds.SequenceEqual(nativeAnimalIds)
    && !existingAnimalIds.SequenceEqual(Enumerable.Repeat(Sym.Int(legacySheepNpcId), nativeAnimalIds.Length)))
    throw new InvalidDataException("Unexpected farm animal IDs; refusing to override another farm variant.");
var sheep = npcIndex.SingleOrDefault(row => row.Length == 2 && row[0] == Sym.Int(legacySheepNpcId));
if (sheep is null || !Is(sheep[1], sheepScript))
    throw new InvalidDataException("Missing legacy sheep script mapping.");
var sheepTokens = patch.Read($"npc/{sheepScript}");
var sheepAnimations = sheepTokens.FindIndex(token => Is(token, "[farm ani]"));
if (sheepAnimations < 0 || sheepTokens.FindIndex(sheepAnimations + 1, token => Is(token, "[/farm ani]")) <= sheepAnimations + 1)
    throw new InvalidDataException("The original sheep script is missing its farm animations.");
var npcCount = npcList.Count;
foreach (var animalId in nativeAnimalIds)
{
    var existing = npcIndex.SingleOrDefault(row => row.Length == 2 && row[0] == animalId);
    if (existing is null)
        npcList.AddRange([animalId, sheep[1]]);
    else if (!Is(existing[1], sheepScript))
        throw new InvalidDataException($"Farm animal ID {animalId} is already assigned to another script.");
}
if (npcList.Count != npcCount)
    patch.Replace(npcIndexPath, npcList, "Register the native farm animal identities as aliases of the existing sheep script.");
for (var i = 0; i < nativeAnimalIds.Length; i++) farm[animalStart + 1 + i] = nativeAnimalIds[i];
if (!farm.SequenceEqual(originalFarm))
    patch.Replace(eventPath, farm, "Align reachable growth tiers and use the native farm animal factory.");

// The client looks up an entrance's target in the minimap, not the map NPC placement.
const string minimapPath = "region/minimap/sheepfarm.mm";
const int landingX = 282, landingY = 146, clientYOffset = 30;
var map = patch.Read("map/town/event/sheepfarm/event_sheepfarm.map");
var walkStart = map.FindIndex(token => Is(token, "[virtual movable area]"));
var walkEnd = map.FindIndex(walkStart + 1, token => Is(token, "[/virtual movable area]"));
if (walkStart < 0 || walkEnd <= walkStart || (walkEnd - walkStart - 1) % 4 != 0
    || !map.Skip(walkStart + 1).Take(walkEnd - walkStart - 1).Chunk(4).Any(row =>
        row.All(token => token.Kind == PvfTokenKind.Int32)
        && landingX >= row[0].Value && landingX < row[0].Value + row[2].Value
        && landingY + clientYOffset >= row[1].Value && landingY + clientYOffset < row[1].Value + row[3].Value))
    throw new InvalidDataException("The sheep farm landing is not inside a walkable rectangle.");

var minimap = patch.Read(minimapPath);
bool HasIndex(int i, string section, int id) => i + 2 < minimap.Count && Is(minimap[i], section)
    && Is(minimap[i + 1], "[index]") && minimap[i + 2] == Sym.Int(id);
var town = Enumerable.Range(0, minimap.Count).Single(i => HasIndex(i, "[town]", 23));
var townEnd = minimap.FindIndex(town + 3, token => Is(token, "[/town]"));
var area = Enumerable.Range(town + 3, townEnd - town - 3).Single(i => HasIndex(i, "[area]", 0));
var areaEnd = minimap.FindIndex(area + 3, token => Is(token, "[/area]"));
if (areaEnd < 0 || areaEnd >= townEnd)
    throw new InvalidDataException("Unclosed sheep farm minimap area.");
var existingLanding = Enumerable.Range(area + 3, areaEnd - area - 3)
    .Where(i => Is(minimap[i], "[npc]") && minimap[i + 1] == Sym.Int(3036)).ToArray();
if (existingLanding.Length == 0)
{
    var grid = minimap.FindIndex(area + 3, token => Is(token, "[grid map]"));
    if (grid < 0 || grid >= areaEnd) throw new InvalidDataException("Missing sheep farm minimap grid.");
    minimap.InsertRange(grid, [patch.Tag("[npc]"), Sym.Int(3036), Sym.Int(landingX), Sym.Int(landingY)]);
    patch.Replace(minimapPath, minimap, "Register a unique walkable landing for the sheep farm entrance.");
}
else if (existingLanding is not [var index] || index + 3 >= areaEnd
    || minimap[index + 2] != Sym.Int(landingX) || minimap[index + 3] != Sym.Int(landingY))
    throw new InvalidDataException("Unexpected sheep farm minimap landing.");

void KeepRows(string startTag, string endTag, int width, Func<Sym[], bool> keep)
{
    var start = farm.FindIndex(token => Is(token, startTag));
    var end = farm.FindIndex(start + 1, token => Is(token, endTag));
    if (start < 0 || end < 0 || (end - start - 1) % width != 0)
        throw new InvalidDataException($"Unexpected farm table {startTag}.");
    var rows = farm.Skip(start + 1).Take(end - start - 1).Chunk(width).Where(keep).SelectMany(row => row).ToArray();
    farm.RemoveRange(start + 1, end - start - 1);
    farm.InsertRange(start + 1, rows);
}

patch.Write(output);
foreach (var line in patch.Log) Console.WriteLine(line);
return 0;
static bool Is(Sym token, string value) => token.IsString && token.Text.Equals(value, StringComparison.OrdinalIgnoreCase);
