using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

const int entrance = 20118;
const int campNpc = 20119;
const int originalEvent = 2285;
const int visibilityEvent = 4115;
const string entrancePath = "npc/chn_3kingdoms_enter.npc";
const string returnPath = "npc/chn_3kingdoms_return.npc";
const int x = 420;
const int y = 260;
string[] seriaRooms =
[
    "map/common/(r)gate_seria.map",
    "map/common/(f)gate_seria.map",
    "map/town/common/(r)gate_seria.map",
    "map/town/common/(f)gate_seria.map",
];

if (args is not [var input, var output])
{
    Console.Error.WriteLine("Usage: PvfThreeKingdomsNpcPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(input);
var entranceNpc = patch.Read(entrancePath);
var entranceGate = EventGate(entranceNpc, entrancePath);
if (entranceGate < 0)
    throw new InvalidDataException($"Missing native event visibility in {entrancePath}.");
if (Placements(patch.Read("map/event_3kingdoms/3kingdoms.map")).Rows.Count(row => row[0].Value == campNpc) != 1)
    throw new InvalidDataException("Expected exactly one existing Three Kingdoms camp NPC.");

var changed = false;
if (entranceNpc[entranceGate + 1].Value != visibilityEvent)
{
    entranceNpc[entranceGate + 1] = Sym.Int(visibilityEvent);
    patch.Replace(entrancePath, entranceNpc, "Use a Three Kingdoms visibility key independent of Kronos.");
    changed = true;
}
var returnNpc = patch.Read(returnPath);
var returnGate = EventGate(returnNpc, returnPath);
if (returnGate >= 0)
{
    // This NPC is the way out for a player still in camp when the schedule ends.
    returnNpc.RemoveRange(returnGate, 2);
    patch.Replace(returnPath, returnNpc, "Keep the way back from camp available after the activity closes.");
    changed = true;
}

foreach (var path in seriaRooms)
{
    var map = patch.Read(path);
    var (end, rows) = Placements(map);
    var placements = rows.Count(row => row[0].Value == entrance);
    if (placements > 1)
        throw new InvalidDataException($"Duplicate Three Kingdoms NPC in {path}.");
    if (placements == 1)
        continue;
    if (rows.Any(row => Math.Abs((long)row[2].Value - x) < 80 && Math.Abs((long)row[3].Value - y) < 75))
        throw new InvalidDataException($"Occupied Three Kingdoms NPC position in {path}.");

    map.InsertRange(end, [Sym.Int(entrance), patch.Tag("[right]"), Sym.Int(x), Sym.Int(y), Sym.Int(0)]);
    patch.Replace(path, map, "Place the entrance NPC once in this Seria room variant.");
    changed = true;
}

const string guildRescue = "dungeon/event/chn_3kingdoms/jang_guild.dgn";
var guildRescueDungeon = patch.Read(guildRescue);
if (EnableSoloEntry(guildRescueDungeon, guildRescue))
{
    patch.Replace(guildRescue, guildRescueDungeon, "Allow solo selection in the guild world map.");
    changed = true;
}

foreach (var guild in new[] { false, true })
{
    var path = guild ? "dungeon/event/chn_3kingdoms/castle_guild.dgn" : "dungeon/event/chn_3kingdoms/castle_normal.dgn";
    var dungeon = patch.Read(path);
    var soloChanged = guild && EnableSoloEntry(dungeon, path);
    if (!RepairCastleRoute(dungeon, path, guild) && !soloChanged)
        continue;
    patch.Replace(path, dungeon, guild
        ? "Connect the side room and use the castle's right-facing door to Lu Bu while keeping solo entry."
        : "Connect the Xiangyang side room.");
    changed = true;
}
foreach (var (path, original) in new[]
{
    ("map/chn_3kingdoms/(2,2)road2_castle_25584.map", "LL"),
    ("map/chn_3kingdoms/(2,2)road2_castle_25591.map", "HH"),
    ("map/chn_3kingdoms/(1,1)road2_castle_guild_25572.map", "LL"),
    ("map/chn_3kingdoms/(2,1)road2_castle_guild_25590.map", "LL"),
})
    changed |= RepairCastleBranchRoom(path, original, junction: true);
foreach (var path in new[]
{
    "map/chn_3kingdoms/(2,1)road3_castle_25585.map",
    "map/chn_3kingdoms/(1,1)road3_castle_guild_25573.map",
})
    changed |= RepairCastleBranchRoom(path, "JJ", junction: false);

foreach (var (path, cinema) in new[]
{
    ("map/chn_3kingdoms/(0,0)start_25565.map", 54850),
    ("map/chn_3kingdoms/(0,0)start_guild_25577.map", 54850),
    ("map/chn_3kingdoms/(0,2)start_castle_25582.map", 54846),
    ("map/chn_3kingdoms/(0,2)start_castle_guild_25570.map", 54846),
})
    changed |= SkipOpeningMovie(path, cinema);

if (!changed)
{
    Console.WriteLine("The Three Kingdoms content already matches.");
    return 0;
}

patch.Write(output);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

int EventGate(List<Sym> npc, string path)
{
    var gate = npc.FindIndex(token => IsTag(token, "[open visible event]"));
    if (gate >= 0 && (gate + 1 >= npc.Count
        || npc[gate + 1] is not { Kind: PvfTokenKind.Int32, Value: originalEvent or visibilityEvent }))
        throw new InvalidDataException($"Unexpected native event visibility in {path}.");
    return gate;
}

bool EnableSoloEntry(List<Sym> dungeon, string path)
{
    const string oldRule = "需同一公会的2人及以上才能进入公会地下城。";
    const string soloRule = "可单人挑战。组队时，全队须属于同一公会。";
    var explain = dungeon.FindIndex(token => IsTag(token, "[explain]"));
    if (explain < 0 || explain + 1 >= dungeon.Count
        || dungeon[explain + 1] is not { Kind: PvfTokenKind.QuotedString, Wide: true, WideText: { } text }
        || !text.Contains(oldRule, StringComparison.Ordinal) && !text.Contains(soloRule, StringComparison.Ordinal))
        throw new InvalidDataException($"Unexpected Three Kingdoms entry description in {path}.");

    var flag = dungeon.FindIndex(token => IsTag(token, "[three kingdoms dungeon]"));
    if (flag < 0 && text.Contains(soloRule, StringComparison.Ordinal))
        return false;
    if (flag >= 0)
    {
        if (flag + 1 >= dungeon.Count || dungeon[flag + 1] is not { Kind: PvfTokenKind.Int32, Value: 1 })
            throw new InvalidDataException($"Unexpected Three Kingdoms guild flag in {path}.");
        dungeon.RemoveRange(flag, 2);
    }
    var newExplain = dungeon.FindIndex(token => IsTag(token, "[explain]")) + 1;
    dungeon[newExplain] = dungeon[newExplain] with { WideText = text.Replace(oldRule, soloRule, StringComparison.Ordinal) };
    return true;
}

bool SkipOpeningMovie(string path, int cinema)
{
    const int narration = 54860;
    const int placementSize = 4;
    var map = patch.Read(path);
    var start = map.FindIndex(token => IsTag(token, "[passive object]"));
    var end = map.FindIndex(token => IsTag(token, "[/passive object]"));
    var count = end - start - 1;
    if (start < 0 || count <= 0 || count % placementSize != 0
        || map.Skip(start + 1).Take(count).Any(token => token.Kind != PvfTokenKind.Int32))
        throw new InvalidDataException($"Unexpected passive-object placement table in {path}.");

    var placements = Enumerable.Range(0, count / placementSize).Select(index => start + 1 + placementSize * index).ToArray();
    var triggers = placements.Where(index => map[index].Value == cinema).ToArray();
    var narrators = placements.Where(index => map[index].Value == narration).ToArray();
    if (triggers.Length == 0 && narrators.Length == 0)
        return false;
    if (triggers.Length != 1 || narrators.Length != 1)
        throw new InvalidDataException($"Unpaired Three Kingdoms opening movie objects in {path}.");

    foreach (var index in triggers.Concat(narrators).OrderDescending())
        map.RemoveRange(index, placementSize);
    patch.Replace(path, map, "Skip the opening movie before combat.");
    return true;
}

bool RepairCastleRoute(List<Sym> dungeon, string path, bool guild)
{
    var maze = TagValue(dungeon, path, "[greed]");
    var original = guild ? "AAJJNNFFFFEE\n AALLGGAAAAAA\n BBGGAAAAAAAA" : "AAJJNNFFEE\n AALLGGAAAA\n BBGGAAAAAA";
    var route = RouteText(dungeon[maze].Text);
    var before = RouteText(original);
    // Row one, columns zero and one: the side room exits east, the junction gains a west exit.
    var after = before.Replace("AALLGG", "BBPPGG", StringComparison.Ordinal);
    if (route != before && route != after || before == after)
        throw new InvalidDataException($"Unexpected Xiangyang maze in {path}.");

    var changedRoute = route != after;
    if (changedRoute)
        dungeon[maze] = WithText(dungeon[maze], dungeon[maze].Text.Replace("AALLGG", "BBPPGG", StringComparison.Ordinal), path);

    var changedDoor = false;
    if (guild)
    {
        // The right-hand boss slot originally used an UpDoor tile. Use the right-facing template from the ordinary castle.
        var first = TagValue(dungeon, path, "[pathgate object]");
        var slots = dungeon.Skip(first).TakeWhile(item => item.Kind == PvfTokenKind.Int32).Select(item => item.Value).ToArray();
        if (slots.Length != 10 || slots[3] != 54856 || slots[4] is not (54855 or 54856))
            throw new InvalidDataException($"Unexpected Xiangyang east door slots in {path}.");
        changedDoor = slots[4] == 54855;
        dungeon[first + 4] = Sym.Int(54856);
    }

    return changedRoute || changedDoor;

    static string RouteText(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
}

bool RepairCastleBranchRoom(string path, string before, bool junction)
{
    var map = patch.Read(path);
    var greed = TagValue(map, path, "[greed]");
    var after = junction ? "PP" : "BB";
    var original = map[greed].Text;
    var tokens = original.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    var changedRoom = tokens.SequenceEqual(new[] { before, before });
    if (!changedRoom && !tokens.SequenceEqual(new[] { before, before, after, after }))
        throw new InvalidDataException($"Unexpected Xiangyang room connections in {path}.");
    if (changedRoom)
        // The side-room MAP is also a valid candidate for the existing northern approach.
        map[greed] = WithText(map[greed], $"{original.TrimEnd()} {after} {after}", path);

    var changedGate = false;
    if (junction)
    {
        // The former west anchor is outside the passage. Use the west-door offset from the approach room.
        var west = TagValue(map, path, "[pathgate pos]");
        if (map[west].Kind != PvfTokenKind.Int32 || map[west + 1].Kind != PvfTokenKind.Int32
            || (map[west].Value, map[west + 1].Value) is not ((-85, 44) or (10, 226)))
            throw new InvalidDataException($"Unexpected Xiangyang west door position in {path}.");
        changedGate = map[west].Value == -85;
        map[west] = Sym.Int(10);
        map[west + 1] = Sym.Int(226);
    }

    if (!changedRoom && !changedGate)
        return false;
    patch.Replace(path, map, "Enable the Xiangyang side-room doorway.");
    return true;
}

static int TagValue(List<Sym> script, string path, string tag)
{
    var index = script.FindIndex(token => IsTag(token, tag));
    return index >= 0 && index + 1 < script.Count
        ? index + 1
        : throw new InvalidDataException($"Missing {tag} in {path}.");
}

static Sym WithText(Sym token, string text, string path)
{
    if (token.Kind != PvfTokenKind.QuotedString)
        throw new InvalidDataException($"Expected a connection string in {path}.");
    return token.Wide ? token with { WideText = text } : token with { Narrow = Encoding.ASCII.GetBytes(text) };
}

static (int End, Sym[][] Rows) Placements(List<Sym> map)
{
    var start = map.FindIndex(token => IsTag(token, "[NPC]"));
    var end = map.FindIndex(token => IsTag(token, "[/NPC]"));
    if (start < 0 || end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException("Unexpected town NPC placement table.");
    var rows = map.Skip(start + 1).Take(end - start - 1).Chunk(5).ToArray();
    if (rows.Any(row => row[0].Kind != PvfTokenKind.Int32
        || !row[1].IsString || row[1].Text is not ("[left]" or "[right]")
        || row.Skip(2).Any(token => token.Kind != PvfTokenKind.Int32)))
        throw new InvalidDataException("Unexpected town NPC placement row.");
    return (end, rows);
}

static bool IsTag(Sym token, string tag) =>
    token.Kind == PvfTokenKind.Identifier && token.Text.Equals(tag, StringComparison.OrdinalIgnoreCase);
