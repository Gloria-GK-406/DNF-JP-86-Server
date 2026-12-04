using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Dfo.Pvf;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;
using Dfo.Pvf.Tokens;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfHalloweenTrainPatch <dev.pvf> <new.pvf>");
    return 2;
}

const string SourceHash = "A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2";
const string Dungeon = "dungeon/event/chn_pumpkin_express/chn_pumpkin_express.dgn";
var sourcePath = Path.GetFullPath(args[0]);
var targetPath = Path.GetFullPath(args[1]);
var source = File.ReadAllBytes(sourcePath);
if (!Convert.ToHexString(SHA256.HashData(source)).Equals(SourceHash, StringComparison.Ordinal))
    throw new InvalidDataException("Unexpected dev PVF. Re-audit DGN 4131 and its account-bound items before patching.");

using var archive = PvfArchive.Open(sourcePath);
var replacements = new Dictionary<int, byte[]>();
Replace(Dungeon, tokens =>
{
    // Restore the three declarations found in the upstream DGN. The dev archive already
    // contains their strings and the complete train and pumpkin room assets.
    InsertBefore(tokens, "[coin limit]", Identifier(21125614, "[event dungeon]"), new(PvfTokenKind.Int32, 1),
        Identifier(21125646, "[event dungeon difficulty]"), new(PvfTokenKind.Int32, 0));
    InsertBefore(tokens, "[disable eplp another dungeon]", Identifier(16462514, "[dungeon type]"),
        ExistingString(PvfTokenKind.QuotedString, 21218572, "halloween dungeon"));
});

foreach (var gate in new[]
{
    "map/common/(r)gate_seria.map", "map/common/(f)gate_seria.map",
    "map/town/silvercrown/(f)gate_silvercrown.map",
})
{
    // Common gate scripts are imported by Underfoot's two variants. Silver Crown has
    // one explicit variant. NPC 20191 already declares the event visibility rule.
    Replace(gate, tokens => InsertBefore(tokens, "[/NPC]", new(PvfTokenKind.Int32, 20191),
        ExistingString(PvfTokenKind.QuotedString, 42024878, "[left]"),
        new(PvfTokenKind.Int32, 537), new(PvfTokenKind.Int32, 260), new(PvfTokenKind.Int32, 0)));
}

var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
PvfCipher.DecryptSection("HeaD", headerBytes);
var header = PvfHeader.Read(headerBytes, source.Length);
var layout = new SectionLayout(header);
var files = source.AsSpan((int)layout.FileTableOffset, layout.FileTableLength).ToArray();
var chunks = new byte[layout.ChunkTableLength + PvfHeader.ChunkEntrySize];
source.AsSpan((int)layout.ChunkTableOffset, layout.ChunkTableLength).CopyTo(chunks);
PvfCipher.DecryptSection("GRPI", chunks.AsSpan(0, layout.ChunkTableLength));
if (BinaryPrimitives.ReadInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength - 8)) != header.BodySize)
    throw new InvalidDataException("Unexpected trailing body data.");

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
{
    raw.Position = 0;
    raw.CopyTo(zlib);
}
var newChunk = compressed.ToArray();
PvfCipher.DecryptSection("BodY", newChunk);
var newBodySize = checked(header.BodySize + newChunk.Length);
BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength), newBodySize);
BinaryPrimitives.WriteInt32LittleEndian(chunks.AsSpan(layout.ChunkTableLength + 4), checked((int)raw.Length));
BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(32), newBodySize);
BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(36), header.ChunkCount + 1);
PvfCipher.DecryptSection("HeaD", headerBytes);
PvfCipher.DecryptSection("GRPI", chunks);

using (var target = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write))
{
    target.Write(headerBytes);
    target.Write(files);
    target.Write(source.AsSpan((int)layout.HashTableOffset, (int)(layout.ChunkTableOffset - layout.HashTableOffset)));
    target.Write(chunks);
    target.Write(source.AsSpan((int)layout.BodyOffset, header.BodySize));
    target.Write(newChunk);
    target.Write(source.AsSpan((int)layout.BodyOffset + header.BodySize));
}

using var candidate = PvfArchive.Open(targetPath);
if (candidate.FileCount != archive.FileCount || candidate.ChunkCount != archive.ChunkCount + 1)
    throw new InvalidDataException("Candidate PVF failed verification.");
for (var i = 0; i < archive.FileCount; i++)
{
    if (replacements.TryGetValue(i, out var expected))
    {
        if (!candidate.GetFileBytes(i).SequenceEqual(expected))
            throw new InvalidDataException($"Unexpected contents of changed PVF entry {i}.");
    }
    else if (candidate.GetEntry(i) != archive.GetEntry(i))
        throw new InvalidDataException($"Unexpected change to unrelated PVF entry {i}.");
}
using var output = File.OpenRead(targetPath);
Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(output))} {targetPath}");
return 0;

void Replace(string path, Action<List<PvfToken>> edit)
{
    var index = archive.FindFile(path);
    if (index < 0 || !archive.GetEntry(index).IsScript)
        throw new InvalidDataException($"Missing PVF script: {path}.");
    var script = archive.OpenScript(index);
    var tokens = new List<PvfToken>();
    while (script.Read(out var token))
        tokens.Add(token);
    edit(tokens);
    var bytes = new byte[tokens.Count * PvfToken.Size];
    for (var i = 0; i < tokens.Count; i++)
    {
        var encoded = bytes.AsSpan(i * PvfToken.Size, PvfToken.Size);
        encoded[0] = (byte)tokens[i].Kind;
        BinaryPrimitives.WriteInt32LittleEndian(encoded[1..], tokens[i].Value);
    }
    replacements.Add(index, bytes);
}

void InsertBefore(List<PvfToken> tokens, string tag, params PvfToken[] additions)
{
    var position = Enumerable.Range(0, tokens.Count).Single(i => tokens[i].Kind == PvfTokenKind.Identifier
        && archive.ResolveString(tokens[i].Value) == tag);
    tokens.InsertRange(position, additions);
}

PvfToken Identifier(int offset, string value) => ExistingString(PvfTokenKind.Identifier, offset, value);

PvfToken ExistingString(PvfTokenKind kind, int offset, string value) =>
    archive.ResolveString(offset) == value ? new(kind, offset)
        : throw new InvalidDataException($"Unexpected PVF string at {offset}.");
