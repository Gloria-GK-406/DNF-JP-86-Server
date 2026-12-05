using System.Buffers.Binary;
using System.IO.Compression;
using Dfo.Pvf;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;
using Dfo.Pvf.Tokens;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfKronosEntrancePatch <source.pvf> <new.pvf>");

const int townId = 108;
const int worldMapId = 113;
const int hermes = 20091;
const int lobbyHermes = 20092;
const int npcArrivalYOffset = 30;
const string townPath = "town/chn_kronos.twn";
const string worldMapPath = "worldmap/kronos.wdm";

using var archive = PvfArchive.Open(args[0]);
var replacements = new Dictionary<int, byte[]>();
Register("town/town.lst", townId, townPath);
Register("worldmap/worldmap.lst", worldMapId, worldMapPath);

var (townIndex, town) = Read(townPath);
var gate = town.FindIndex(token => Text(token) == "[dungeon gate]");
if (gate < 0 || town[gate + 1] != Int(107))
    throw new InvalidDataException("The original Kronos gate was not found.");
town[gate + 1] = Int(worldMapId);
Save(townIndex, town);

RedirectPassage("map/event_kronos/kronos0.map", 1);
RedirectPassage("map/event_kronos/kronos.map", 0);
PatchMinimapDestinations();

// The server owns the plaza placement; reject an input that would show two Hermes NPCs.
var (_, plaza) = Read("map/town/underfoot/underfoot_npcplaza.map");
var npcStart = plaza.FindIndex(token => Text(token) == "[NPC]");
var npcEnd = plaza.FindIndex(token => Text(token) == "[/NPC]");
if (npcStart < 0 || npcEnd <= npcStart || (npcEnd - npcStart - 1) % 5 != 0)
    throw new InvalidDataException("Unexpected Underfoot plaza NPC list.");
if (Enumerable.Range(0, (npcEnd - npcStart - 1) / 5).Any(row => plaza[npcStart + 1 + row * 5] == Int(hermes)))
    throw new InvalidDataException("The source already places Hermes in the plaza. Use the unmodified dev PVF.");

// The managed activity owns both invitations. Disable the surviving ungated guild refill.
var (refillIndex, refill) = Read("etc/chn_server_limititemusageinfo.etc");
var refillStart = refill.FindIndex(token => Text(token) == "[refill item]");
var refillEnd = refill.FindIndex(token => Text(token) == "[/refill item]");
if (refillStart < 0 || refillEnd <= refillStart || (refillEnd - refillStart - 1) % 4 != 0)
    throw new InvalidDataException("Unexpected PVF refill records.");
var guildRefill = Enumerable.Range(0, (refillEnd - refillStart - 1) / 4).Select(row => refillStart + 1 + row * 4)
    .Single(index => refill[index] == Int(10005948));
if (refill[guildRefill + 1] != Int(3) || refill[guildRefill + 3] != Int(0))
    throw new InvalidDataException("Unexpected Kronos guild ticket refill.");
refill[guildRefill + 1] = Int(0);
Save(refillIndex, refill);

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
Console.WriteLine($"Kronos town {townId}, world map {worldMapId}, NPC {hermes}. Verified {replacements.Count} changed scripts.");

void Register(string listPath, int id, string resource)
{
    var (listIndex, list) = Read(listPath);
    var resourceIndex = archive.FindFile(resource);
    if (resourceIndex < 0) throw new InvalidDataException($"Missing PVF resource: {resource}.");
    var nameOffset = archive.GetEntry(resourceIndex).NameOffset;
    var fileName = archive.ResolveString(nameOffset);
    if (list.Count % 2 != 0 || Enumerable.Range(0, list.Count / 2).Any(row =>
        list[row * 2].Kind != PvfTokenKind.Int32 || list[row * 2 + 1].Kind != PvfTokenKind.QuotedString
        || list[row * 2].Value == id || string.Equals(Text(list[row * 2 + 1]), fileName, StringComparison.OrdinalIgnoreCase)))
        throw new InvalidDataException($"Unexpected rows or an existing registration in {listPath}.");
    list.AddRange([Int(id), new(PvfTokenKind.QuotedString, nameOffset)]);
    Save(listIndex, list);
}

void RedirectPassage(string path, int area)
{
    var (index, tokens) = Read(path);
    var start = tokens.FindIndex(token => Text(token) == "[town movable area]");
    var end = tokens.FindIndex(token => Text(token) == "[/town movable area]");
    if (start < 0 || end <= start || (end - start - 1) % 6 != 0)
        throw new InvalidDataException($"Unexpected town passage section: {path}.");
    var destination = Enumerable.Range(0, (end - start - 1) / 6).Select(row => start + 5 + row * 6)
        .Single(at => tokens[at] == Int(102) && tokens[at + 1] == Int(area));
    tokens[destination] = Int(townId);
    Save(index, tokens);
}

void PatchMinimapDestinations()
{
    var (index, tokens) = Read("region/minimap/arad.mm");
    var oldNpc = Enumerable.Range(0, tokens.Count - 3)
        .Single(i => Text(tokens[i]) == "[npc]" && tokens[i + 1] == Int(lobbyHermes));
    var kronosTown = tokens.FindLastIndex(oldNpc, token => Text(token) == "[town]");
    var oldArea = tokens.FindLastIndex(oldNpc, token => Text(token) == "[area]");
    if (kronosTown < 0 || oldArea < kronosTown
        || !DeclaresIndex(kronosTown, 103) || !DeclaresIndex(oldArea, 1)
        || tokens[oldNpc + 2] != Int(1105) || tokens[oldNpc + 3] != Int(255)
        || Enumerable.Range(0, tokens.Count - 3).Any(i => Text(tokens[i]) == "[npc]" && tokens[i + 1] == Int(hermes)))
        throw new InvalidDataException("Unexpected Hermes destinations in the Arad minimap.");

    var npcTag = tokens[oldNpc];
    tokens[kronosTown + 2] = Int(townId);
    tokens.RemoveRange(oldNpc, 4);

    var lobbyGate = town.FindIndex(token => Text(token) == "[gate]");
    if (lobbyGate < 0 || town[lobbyGate + 1].Kind != PvfTokenKind.Int32 || town[lobbyGate + 2].Kind != PvfTokenKind.Int32)
        throw new InvalidDataException("The Kronos lobby must declare its arrival position.");

    // A21 adds 30 to the minimap Y on NPC travel. Keep the lobby arrival on its declared gate.
    tokens.InsertRange(EndOfArea(kronosTown, 0),
        [npcTag, Int(lobbyHermes), town[lobbyGate + 1], Int(town[lobbyGate + 2].Value - npcArrivalYOffset)]);
    var underfootTown = Enumerable.Range(0, tokens.Count - 2)
        .Single(i => Text(tokens[i]) == "[town]" && DeclaresIndex(i, 2));
    // Place the return just in front of the dynamic Hermes at (670,205).
    tokens.InsertRange(EndOfArea(underfootTown, 4), [npcTag, Int(hermes), Int(670), Int(205)]);
    Save(index, tokens);

    bool DeclaresIndex(int start, int value) => Text(tokens[start + 1]) == "[index]" && tokens[start + 2] == Int(value);

    int EndOfArea(int townStart, int area)
    {
        var townEnd = tokens.FindIndex(townStart + 1, token => Text(token) == "[/town]");
        if (townEnd < 0)
            throw new InvalidDataException("Unclosed town section in the Arad minimap.");
        var areaStart = Enumerable.Range(townStart + 3, townEnd - townStart - 3)
            .Single(i => Text(tokens[i]) == "[area]" && DeclaresIndex(i, area));
        var areaEnd = tokens.FindIndex(areaStart + 1, townEnd - areaStart - 1, token => Text(token) == "[/area]");
        if (areaEnd < 0)
            throw new InvalidDataException("Unclosed area section in the Arad minimap.");
        return areaEnd;
    }
}

string? Text(PvfToken token) => token.IsString ? archive.ResolveString(token.Value) : null;
static PvfToken Int(int value) => new(PvfTokenKind.Int32, value);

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
