using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Dfo.Pvf;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;
using Dfo.Pvf.Tokens;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfBeanstalkPatch <dev Script.pvf> <new Script.pvf>");
    return 2;
}

const int npcId = 20145;
const int potionId = 490001021;
const string leafPath = "stackable/chn_490001020.stk";
const string potionPath = "stackable/chn_490001021.stk";
var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (File.Exists(output) || input.Equals(output, StringComparison.OrdinalIgnoreCase))
    throw new IOException("Output must be a new file.");
using var archive = PvfArchive.Open(input);
foreach (var resource in new[] { "npc/chn_event_2016_fighter_and_beantree.npc", "itemshop/event_fighter_and_beantree.shp",
    leafPath, potionPath, "dungeon/event/chn_fighter_and_beantree/chn_fighter_and_beantree.dgn" })
{
    if (archive.FindFile(resource) < 0) throw new InvalidDataException($"Missing existing resource: {resource}");
}

var paths = new[] { "map/common/(f)gate_seria.map", "map/common/(r)gate_seria.map",
    "map/town/common/(f)gate_seria.map", "map/town/common/(r)gate_seria.map" };
var replacements = new Dictionary<int, byte[]>();
foreach (var path in paths)
{
    var index = archive.FindFile(path);
    if (index < 0 || !archive.GetEntry(index).IsScript) throw new InvalidDataException($"Missing map: {path}");
    var tokens = ReadTokens(index);
    var start = tokens.FindIndex(token => IsTag(token, "[NPC]"));
    var end = tokens.FindIndex(token => IsTag(token, "[/NPC]"));
    if (start < 0 || end <= start || (end - start - 1) % 5 != 0)
        throw new InvalidDataException($"Unexpected NPC list format: {path}");
    var direction = tokens[start + 2];
    if (!direction.IsString || archive.ResolveString(direction.Value) is not ("[left]" or "[right]"))
        throw new InvalidDataException($"Unexpected NPC direction: {path}");
    if (Enumerable.Range(0, (end - start - 1) / 5).Any(i => tokens[start + 1 + i * 5] == Integer(npcId)))
        continue;
    tokens.InsertRange(end, [Integer(npcId), direction, Integer(540), Integer(264), Integer(0)]);
    replacements.Add(index, EncodeTokens(tokens));
    Console.WriteLine(path);
}

// Reuse the leaf's slot-only A21 right-click action. The server selects the
// effect by the owned template, so right-clicking the potion feeds the vine.
var leaf = ReadTokens(archive.FindFile(leafPath));
var leafAction = ActionOffset(leaf, leafPath);
if (archive.ResolveString(leaf[leafAction].Value) != "[compound item]" || leaf[leafAction + 1] != Integer(potionId))
    throw new InvalidDataException($"Unexpected right-click action: {leafPath}");
var potionIndex = archive.FindFile(potionPath);
var potion = ReadTokens(potionIndex);
var potionAction = ActionOffset(potion, potionPath);
if (potion[potionAction] != leaf[leafAction] || potion[potionAction + 1] != leaf[leafAction + 1])
{
    if (archive.ResolveString(potion[potionAction].Value) != "[Red envelope item]" || potion[potionAction + 1] != Integer(0))
        throw new InvalidDataException($"Unexpected original potion action: {potionPath}");
    potion[potionAction] = leaf[leafAction];
    potion[potionAction + 1] = leaf[leafAction + 1];
    replacements.Add(potionIndex, EncodeTokens(potion));
    Console.WriteLine(potionPath);
}
if (replacements.Count == 0) throw new InvalidDataException("The source already contains the Beanstalk changes.");

var source = File.ReadAllBytes(input);
var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
PvfCipher.DecryptSection("HeaD", headerBytes);
var header = PvfHeader.Read(headerBytes, source.Length);
var layout = new SectionLayout(header);
var table = source.AsSpan((int)layout.FileTableOffset, layout.FileTableLength).ToArray();
var chunkTable = source.AsSpan((int)layout.ChunkTableOffset, layout.ChunkTableLength).ToArray();
PvfCipher.DecryptSection("GRPI", chunkTable);
if (BinaryPrimitives.ReadInt32LittleEndian(chunkTable.AsSpan(chunkTable.Length - 8)) != header.BodySize)
    throw new InvalidDataException("The source has unindexed body bytes.");

using var raw = new MemoryStream();
foreach (var (index, bytes) in replacements)
{
    var row = table.AsSpan(index * PvfHeader.FileEntrySize, PvfHeader.FileEntrySize);
    BinaryPrimitives.WriteInt32LittleEndian(row[8..], header.ChunkCount);
    BinaryPrimitives.WriteInt32LittleEndian(row[12..], checked((int)raw.Length));
    BinaryPrimitives.WriteInt32LittleEndian(row[16..], bytes.Length);
    raw.Write(bytes);
}
using var compressed = new MemoryStream();
using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) raw.WriteTo(zlib);
var chunk = compressed.ToArray();
PvfCipher.DecryptSection("BodY", chunk);
var newChunkTable = new byte[chunkTable.Length + PvfHeader.ChunkEntrySize];
chunkTable.CopyTo(newChunkTable, 0);
var bodySize = checked(header.BodySize + chunk.Length);
BinaryPrimitives.WriteInt32LittleEndian(newChunkTable.AsSpan(chunkTable.Length), bodySize);
BinaryPrimitives.WriteInt32LittleEndian(newChunkTable.AsSpan(chunkTable.Length + 4), checked((int)raw.Length));
BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(32), bodySize);
BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(36), header.ChunkCount + 1);
PvfCipher.DecryptSection("HeaD", headerBytes);
PvfCipher.DecryptSection("GRPI", newChunkTable);

using (var target = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
{
    target.Write(headerBytes);
    target.Write(table);
    target.Write(source.AsSpan((int)layout.HashTableOffset, (int)(layout.ChunkTableOffset - layout.HashTableOffset)));
    target.Write(newChunkTable);
    target.Write(source.AsSpan((int)layout.BodyOffset, header.BodySize));
    target.Write(chunk);
    target.Write(source.AsSpan((int)layout.BodyOffset + header.BodySize));
}
using var patched = PvfArchive.Open(output);
if (patched.FileCount != archive.FileCount || patched.ChunkCount != archive.ChunkCount + 1)
    throw new InvalidDataException("Unexpected archive counts.");
for (var index = 0; index < archive.FileCount; index++)
{
    if (replacements.TryGetValue(index, out var expected))
    {
        if (!patched.GetFileBytes(index).SequenceEqual(expected)) throw new InvalidDataException($"Entry mismatch: {index}");
    }
    else if (patched.GetEntry(index) != archive.GetEntry(index))
        throw new InvalidDataException($"Unexpected entry change: {index}");
}
using var outputStream = File.OpenRead(output);
Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(outputStream))}  {output}");
return 0;

bool IsTag(PvfToken token, string tag) =>
    token.Kind == PvfTokenKind.Identifier && archive.ResolveString(token.Value).Equals(tag, StringComparison.OrdinalIgnoreCase);
List<PvfToken> ReadTokens(int index)
{
    var reader = archive.OpenScript(index);
    var tokens = new List<PvfToken>();
    while (reader.Read(out var token)) tokens.Add(token);
    return tokens;
}

int ActionOffset(List<PvfToken> tokens, string path)
{
    var offset = tokens.FindIndex(token => IsTag(token, "[action type]"));
    if (offset < 0 || offset + 3 >= tokens.Count || !tokens[offset + 1].IsString
        || !IsTag(tokens[offset + 3], "[/action type]"))
        throw new InvalidDataException($"Unexpected action section: {path}");
    return offset + 1;
}

static byte[] EncodeTokens(IReadOnlyList<PvfToken> tokens)
{
    var bytes = new byte[tokens.Count * PvfToken.Size];
    for (var i = 0; i < tokens.Count; i++)
    {
        bytes[i * PvfToken.Size] = (byte)tokens[i].Kind;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * PvfToken.Size + 1), tokens[i].Value);
    }
    return bytes;
}

static PvfToken Integer(int value) => new(PvfTokenKind.Int32, value);
