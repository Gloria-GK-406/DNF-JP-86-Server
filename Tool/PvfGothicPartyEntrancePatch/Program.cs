using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Dfo.Pvf;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfGothicPartyEntrancePatch <source.pvf> <new.pvf>");

const int worldMapId = 114;
const int cat = 20079;
const int hallGuide = 20078;
const int plazaReturn = 444;
const string sourceHash = "A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2";
using (var input = File.OpenRead(args[0]))
    if (Convert.ToHexString(SHA256.HashData(input)) != sourceHash)
        throw new InvalidDataException("Use the audited content:0.3.3-dev.1 archive.");

using var archive = PvfArchive.Open(args[0]);
var replacements = new Dictionary<int, byte[]>();

var (worldIndex, world) = Read("worldmap/worldmap.lst");
if (world.Where((_, index) => index % 2 == 0).Contains(Int(worldMapId)))
    throw new InvalidDataException("World map slot already in use.");
var gothWorldIndex = archive.FindFile("worldmap/gothloli.wdm");
world.AddRange([Int(worldMapId), new(PvfTokenKind.QuotedString, archive.GetEntry(gothWorldIndex).NameOffset)]);
Save(worldIndex, world);

var (townIndex, town) = Read("town/underfoot.twn");
var area = Enumerable.Range(0, town.Count - 2).Single(index =>
    Text(town[index]) == "[area]" && town[index + 1] == Int(65)
    && string.Equals(Text(town[index + 2]), "Zombi/gothloli.map", StringComparison.OrdinalIgnoreCase));
var gate = Enumerable.Range(area, town.FindIndex(area, t => Text(t) == "[/area]") - area)
    .Single(index => Text(town[index]) == "[dungeon gate]");
if (town[gate + 1] != Int(104)) throw new InvalidDataException("Unexpected Gothic Party gate mapping.");
town[gate + 1] = Int(worldMapId);
Save(townIndex, town);

// Use a static destination for the cat's move-town menu. The hall's right exit opens the local world map.
var (hallIndex, hall) = Read("map/zombi/gothloli.map");
var hallNpc = hall.FindIndex(token => Text(token) == "[NPC]");
var hallNpcEnd = hall.FindIndex(token => Text(token) == "[/NPC]");
if (hallNpc < 0 || hallNpcEnd != hallNpc + 6 || hall[hallNpc + 1] != Int(cat))
    throw new InvalidDataException("Unexpected Gothic Party hall NPC placement.");
hall[hallNpc + 1] = Int(hallGuide);
var walkable = hall.FindIndex(token => Text(token) == "[virtual movable area]");
hall.InsertRange(walkable, [Tag("[town movable area]"), .. Integers(10, 240, 70, 85, 2, 4),
    .. Integers(718, 240, 80, 85, -1, -1), Tag("[/town movable area]")]);
Save(hallIndex, hall);

// A21 resolves NPC travel from this regional table, separately from the NPC placements.
var (minimapIndex, minimap) = Read("region/minimap/arad.mm");
var underfoot = Enumerable.Range(0, minimap.Count - 2)
    .Single(index => DeclaresMinimapIndex(index, "[town]", 2));
var underfootEnd = minimap.FindIndex(underfoot, token => Text(token) == "[/town]");
if (underfootEnd < 0)
    throw new InvalidDataException("Unclosed Underfoot minimap section.");
var underfootAreas = Enumerable.Range(underfoot + 3, underfootEnd - underfoot - 3);
var plazaMinimap = underfootAreas.Single(index => DeclaresMinimapIndex(index, "[area]", 4));
var plazaMinimapEnd = minimap.FindIndex(plazaMinimap, token => Text(token) == "[/area]");
if (plazaMinimapEnd < 0 || plazaMinimapEnd > underfootEnd
    || !Enumerable.Range(plazaMinimap + 3, plazaMinimapEnd - plazaMinimap - 3)
        .Any(index => Text(minimap[index]) == "[npc]" && minimap[index + 1] == Int(plazaReturn))
    || underfootAreas.Any(index => DeclaresMinimapIndex(index, "[area]", 65))
    || Enumerable.Range(0, minimap.Count - 1)
        .Any(index => Text(minimap[index]) == "[npc]" && minimap[index + 1] == Int(hallGuide)))
    throw new InvalidDataException("Unexpected Gothic Party minimap destinations.");

var nextEventArea = underfootAreas.Single(index => DeclaresMinimapIndex(index, "[area]", 69));
// The client adds 30 to the recorded Y before requesting a transfer to (510, 270).
minimap.InsertRange(nextEventArea,
    [Tag("[area]"), Tag("[index]"), Int(65), Tag("[type]"), Int(0),
     Tag("[real rect]"), .. Integers(6, 227, 806, 367),
     Tag("[project rect]"), .. Integers(365, 540, 395, 556),
     Tag("[npc]"), .. Integers(hallGuide, 510, 240), Tag("[/area]")]);
Save(minimapIndex, minimap);

bool DeclaresMinimapIndex(int index, string section, int id) =>
    Text(minimap[index]) == section && Text(minimap[index + 1]) == "[index]" && minimap[index + 2] == Int(id);

var (dungeonIndex, dungeon) = Read("dungeon/event/gothloli/gothloli.dgn");
var scheduleStart = dungeon.FindIndex(token => Text(token) == "[schedule]");
var scheduleEnd = dungeon.FindIndex(token => Text(token) == "[/schedule]");
if (scheduleStart < 0 || scheduleEnd <= scheduleStart || dungeon[scheduleStart + 1] != Int(2256))
    throw new InvalidDataException("Unexpected legacy event schedule.");
dungeon.RemoveRange(scheduleStart, scheduleEnd - scheduleStart + 1);
Save(dungeonIndex, dungeon);

var (npcIndex, npc) = Read("npc/gothloli_npc.npc");
var catMove = npc.FindIndex(token => Text(token) == "[move town]");
var catRoleEnd = npc.FindIndex(token => Text(token) == "[/role]");
if (catMove < 0 || catRoleEnd != catMove + 4 || npc[catMove + 1] != Int(hallGuide)
    || Text(npc[catMove + 2]) != "[enter event dungeon]" || npc[catMove + 3] != Int(0))
    throw new InvalidDataException("Unexpected Gothic Party cat menu.");
npc.RemoveRange(catMove + 2, 2);
Save(npcIndex, npc);

var (guideIndex, guide) = Read("npc/gothloli_seria.npc");
var guideRole = guide.FindIndex(token => Text(token) == "[role]");
var guideRoleEnd = guide.FindIndex(token => Text(token) == "[/role]");
if (guideRole < 0 || guideRoleEnd != guideRole + 5 || Text(guide[guideRole + 1]) != "[item shop]"
    || Text(guide[guideRole + 3]) != "[move town]")
    throw new InvalidDataException("Unexpected Gothic Party guide menu.");
guide[guideRole + 4] = Int(plazaReturn);
guide.RemoveRange(guideRole + 1, 2);
var (_, seria) = Read("npc/Seria.npc");
foreach (var label in new[] { "[name]", "[field name]" })
{
    var sourceName = seria[seria.FindIndex(token => Text(token) == label) + 1];
    var targetName = guide.FindIndex(token => Text(token) == label) + 1;
    if (targetName == 0 || string.IsNullOrWhiteSpace(Text(sourceName))
        || !guide[targetName].IsString || !string.IsNullOrEmpty(Text(guide[targetName])))
        throw new InvalidDataException($"Unexpected Gothic Party guide label {label}.");
    guide[targetName] = sourceName;
}
Save(guideIndex, guide);

var (shopIndex, shop) = Read("itemshop/gothloli_npc.shp");
var npcField = shop.FindIndex(token => Text(token) == "[NPC]");
if (shop[npcField + 1] != Int(20028)) throw new InvalidDataException("Unexpected shop owner.");
shop[npcField + 1] = Int(cat);
Save(shopIndex, shop);

// Replace the client-only random APC spawners with four registered opponents for this candidate.
var (roomIndex, room) = Read("map/gothloli/25547.map");
var objectStart = room.FindIndex(token => Text(token) == "[passive object]");
var objectEnd = room.FindIndex(token => Text(token) == "[/passive object]");
if (objectEnd <= objectStart || (objectEnd - objectStart - 1) % 4 != 0)
    throw new InvalidDataException("Unexpected APC room object records.");
var makers = 0;
for (var index = objectEnd - 4; index > objectStart; index -= 4)
{
    if (room[index] != Int(55015)) continue;
    room.RemoveRange(index, 4);
    makers++;
}
if (makers != 4) throw new InvalidDataException("Expected four APC makers.");
var apcs = new List<PvfToken> { Tag("[ai character]") };
int[] roster = [14989, 9991, 29995, 29994];
for (var row = 0; row < roster.Length; row++)
{
    apcs.AddRange(Integers(roster[row], 390 + row % 2 * 280, 217 + row / 2 * 72, 0));
    apcs.AddRange([Tag("[monster]") with { Kind = PvfTokenKind.QuotedString }, Tag("[normal]") with { Kind = PvfTokenKind.QuotedString }, Int(0), Int(0)]);
}
apcs.Add(Tag("[/ai character]"));
room.InsertRange(room.FindIndex(token => Text(token) == "[event monster position]"), apcs);
Save(roomIndex, room);

WritePatchedArchive(args[0], args[1], replacements);
using var result = PvfArchive.Open(args[1]);
if (result.FileCount != archive.FileCount || result.ChunkCount != archive.ChunkCount + 1)
    throw new InvalidDataException("Patched PVF index count is invalid.");
for (var index = 0; index < archive.FileCount; index++)
{
    var before = archive.GetEntry(index);
    var after = result.GetEntry(index);
    if (replacements.TryGetValue(index, out var expected))
    {
        if (before.NameOffset != after.NameOffset || before.PathOffset != after.PathOffset || before.DataType != after.DataType
            || !result.GetFileBytes(index).SequenceEqual(expected))
            throw new InvalidDataException($"Replacement could not be read back at entry {index}.");
    }
    else if (before != after)
        throw new InvalidDataException($"An unrelated PVF entry changed at index {index}.");
}
Console.WriteLine($"Gothic Party hall 2/65, world map {worldMapId}, NPC {cat}. Verified {replacements.Count} changed scripts.");

string? Text(PvfToken token) => token.IsString ? archive.ResolveString(token.Value) : null;
static PvfToken Int(int value) => new(PvfTokenKind.Int32, value);
static IEnumerable<PvfToken> Integers(params int[] values) => values.Select(Int);
PvfToken Tag(string value)
{
    var reference = archive.GetTag(PvfField.Tokens(value));
    return reference.IsResolved ? new(PvfTokenKind.Identifier, reference.Offset)
        : throw new InvalidDataException($"Missing interned PVF tag {value}.");
}

(int Index, List<PvfToken> Tokens) Read(string path)
{
    var index = archive.FindFile(path);
    if (index < 0 || !archive.GetEntry(index).IsScript)
        throw new InvalidDataException($"Missing PVF script: {path}.");
    var reader = archive.OpenScript(index);
    var tokens = new List<PvfToken>();
    while (reader.Read(out var token)) tokens.Add(token);
    return (index, tokens);
}

void Save(int index, List<PvfToken> tokens)
{
    var bytes = new byte[tokens.Count * PvfToken.Size];
    for (var i = 0; i < tokens.Count; i++)
    {
        var offset = i * PvfToken.Size;
        bytes[offset] = (byte)tokens[i].Kind;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + 1), tokens[i].Value);
    }
    replacements.Add(index, bytes);
}

static void WritePatchedArchive(string input, string output, Dictionary<int, byte[]> replacements)
{
    var source = File.ReadAllBytes(input);
    var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
    PvfCipher.DecryptSection("HeaD", headerBytes);
    var header = PvfHeader.Read(headerBytes, source.Length);
    var layout = new SectionLayout(header);
    var files = source.AsSpan((int)layout.FileTableOffset, layout.FileTableLength).ToArray();
    var chunks = source.AsSpan((int)layout.ChunkTableOffset, layout.ChunkTableLength).ToArray();
    PvfCipher.DecryptSection("GRPI", chunks);
    if (BinaryPrimitives.ReadInt32LittleEndian(chunks.AsSpan(chunks.Length - PvfHeader.ChunkEntrySize)) != header.BodySize)
        throw new InvalidDataException("The last existing chunk does not end at the body boundary.");

    using var raw = new MemoryStream();
    foreach (var (index, bytes) in replacements)
    {
        var row = files.AsSpan(index * PvfHeader.FileEntrySize, PvfHeader.FileEntrySize);
        BinaryPrimitives.WriteInt32LittleEndian(row[8..], header.ChunkCount);
        BinaryPrimitives.WriteInt32LittleEndian(row[12..], checked((int)raw.Length));
        BinaryPrimitives.WriteInt32LittleEndian(row[16..], bytes.Length);
        raw.Write(bytes);
    }
    using var compressed = new MemoryStream();
    using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        raw.WriteTo(zlib);
    var body = compressed.ToArray();
    PvfCipher.DecryptSection("BodY", body);

    var bodySize = checked(header.BodySize + body.Length);
    var chunkOffset = chunks.Length;
    Array.Resize(ref chunks, chunkOffset + PvfHeader.ChunkEntrySize);
    BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(chunkOffset), bodySize);
    BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(chunkOffset + 4), checked((int)raw.Length));
    BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(32), bodySize);
    BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(36), checked(header.ChunkCount + 1));
    PvfCipher.DecryptSection("HeaD", headerBytes);
    PvfCipher.DecryptSection("GRPI", chunks);

    // Only the selected script rows point into the appended chunk.
    using var target = new FileStream(output, FileMode.CreateNew, FileAccess.Write);
    target.Write(headerBytes);
    target.Write(files);
    target.Write(source.AsSpan((int)layout.HashTableOffset, (int)(layout.ChunkTableOffset - layout.HashTableOffset)));
    target.Write(chunks);
    target.Write(source.AsSpan((int)layout.BodyOffset, header.BodySize));
    target.Write(body);
    target.Write(source.AsSpan((int)layout.BodyOffset + header.BodySize));
}
