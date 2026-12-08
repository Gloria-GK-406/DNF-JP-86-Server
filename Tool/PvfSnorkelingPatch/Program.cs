using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Dfo.Pvf;
using Dfo.Pvf.Codec;
using Dfo.Pvf.Container;
using Dfo.Pvf.Tokens;
using Dfo.Server.Data.Events;

if (args.Length != 3 || !int.TryParse(args[2], out var phase) || phase is < 1 or > 3)
{
    Console.Error.WriteLine("Usage: PvfSnorkelingPatch <source.pvf> <new.pvf> <phase 1..3>");
    return 1;
}

var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (File.Exists(output) || input.Equals(output, StringComparison.OrdinalIgnoreCase))
    throw new IOException("Refuse to overwrite an archive.");

using var archive = PvfArchive.Open(input);
var edits = new Dictionary<int, byte[]>();
var sharkMapPath = $"map/{SnorkelingContent.SharkRegularMapPath}";
var alternateSharkMapPath = $"map/{SnorkelingContent.SharkAlternateMapPath}";
const string sharkNpcPath = "npc/chn_summer_shark.npc";
const string shopPath = "itemshop/chn_summer_shark.shp";
const string eventPath = "event/chn_event/chn_snorkeling.evt";
const int originalCoral = 490002344;
var coral = SnorkelingContent.Coral(phase);
var chanceTicket = SnorkelingContent.ChanceTicket(phase);
var sharkMap = Read(sharkMapPath);
const int npcWidth = 5;
var sharkRow = NpcRows(sharkMap)
    .Single(start => sharkMap[start] == Number(SnorkelingContent.NpcId));
if (sharkMap[sharkRow + 1] is not { Kind: PvfTokenKind.QuotedString } direction
    || archive.ResolveString(direction.Value) != "[left]"
    || sharkMap[sharkRow + 2] != Number(SnorkelingContent.SharkX)
    || sharkMap[sharkRow + 3] != Number(SnorkelingContent.SharkY)
    || sharkMap[sharkRow + 4] != Number(0))
    throw new InvalidDataException("The shark placement has changed in the source archive.");
RequireInt(Read(sharkNpcPath), "[open visible event]", SnorkelingContent.EventId);

// Use the original native point and activity gate in either regional Seria room script.
var alternateMap = Read(alternateSharkMapPath);
var alternateRows = NpcRows(alternateMap);
var placement = sharkMap.GetRange(sharkRow, npcWidth);
var alternatePlacement = alternateRows.Where(start => alternateMap[start] == Number(SnorkelingContent.NpcId)).ToArray();
if (alternatePlacement.Length == 0)
{
    alternateMap.InsertRange(Find(alternateMap, "[/NPC]"), placement);
    Save(alternateSharkMapPath, alternateMap);
}
else if (alternatePlacement is not [var row] || !alternateMap.GetRange(row, npcWidth).SequenceEqual(placement))
    throw new InvalidDataException("The alternate Seria room has a different shark placement.");

int[] common = [SnorkelingContent.UpgradeTicket, 490002426, 490002427, 490002435, 490002436];
int[] phaseOffers = phase switch
{
    1 => [490002428, 490002434],
    2 => [coral, 490002429, 490002430],
    _ => [coral, 490002431, 490002432],
};

var shop = Read(shopPath);
RequireInt(shop, "[NPC]", SnorkelingContent.NpcId);
ReplaceList(shop, "[item list]", [common[0], chanceTicket, .. phaseOffers, .. common.Skip(1)]);
Save(shopPath, shop);

var ticketPath = Stackable(chanceTicket);
var ticket = Read(ticketPath);
if (ticket.Any(token => IsTag(token, "[need material]") || IsTag(token, "[daily purchase limit]")
    || IsTag(token, "[reset daily purchase item]")))
    throw new InvalidDataException("The chance ticket already declares a shop price or limit.");
var upgradeTemplate = Read(Stackable(SnorkelingContent.UpgradeTicket));
var materialTerms = upgradeTemplate.GetRange(Find(upgradeTemplate, "[need material]"), 4);
if (!IsTag(materialTerms[3], "[/need material]"))
    throw new InvalidDataException("Expected one material in the upgrade ticket price template.");
SetInt(materialTerms, 1, coral);
SetInt(materialTerms, 2, SnorkelingContent.ChanceTicketPrice);
ticket.AddRange(materialTerms);
var dailyLimit = upgradeTemplate.GetRange(Find(upgradeTemplate, "[daily purchase limit]"), 3);
SetInt(dailyLimit, 2, 1);
ticket.AddRange(dailyLimit);
var dailyResetTemplate = Read("stackable/10096296.stk");
ticket.Add(dailyResetTemplate[Find(dailyResetTemplate, "[reset daily purchase item]")]);
Save(ticketPath, ticket);

foreach (var id in common)
{
    var path = Stackable(id);
    var item = Read(path);
    RequireInt(item, "[need material]", originalCoral);
    SetInt(item, Find(item, "[need material]") + 1, coral);
    Save(path, item);
}

var activity = Read(eventPath);
var rewardStart = Find(activity, "[reward list]") + 1;
foreach (var offset in new[] { 0, 10 })
{
    if (activity[rewardStart + offset] != Number(originalCoral))
        throw new InvalidDataException("The base snorkeling reward table has changed.");
    SetInt(activity, rewardStart + offset, coral);
}
Save(eventPath, activity);

for (var id = 490002346; id <= 490002353; id++)
{
    var path = Stackable(id);
    var fish = Read(path);
    var find = fish.FindIndex(t => t == Number(originalCoral));
    if (find < 0 || fish.Count(token => token == Number(originalCoral)) != 1
        || !IsTag(fish[find - 2], "[etc]") || fish[find + 1] != Number(10000))
        throw new InvalidDataException($"Unexpected fish contents in {path}.");
    SetInt(fish, find, coral);
    if (id is 490002349 or 490002353)
    {
        var ticketOffset = fish.FindIndex(t => t == Number(490002342));
        if (ticketOffset < 2 || !IsTag(fish[ticketOffset - 2], "[etc]"))
            throw new InvalidDataException($"Missing third phase ticket in {path}.");
        SetInt(fish, ticketOffset, chanceTicket);
    }
    Save(path, fish);
}

foreach (var id in phaseOffers.Where(id => id != coral))
    RequireInt(Read(Stackable(id)), "[need material]", coral);
if (phase > 1)
    RequireInt(Read(Stackable(coral)), "[need material]", SnorkelingContent.Coral(phase - 1));
if (edits.Count == 0)
    throw new InvalidDataException("Source already matches the requested patch.");

WriteArchive(input, output, edits);
using (var patched = PvfArchive.Open(output))
{
    if (patched.FileCount != archive.FileCount || patched.ChunkCount != archive.ChunkCount + 1)
        throw new InvalidDataException("Patched archive counts differ.");
    for (var i = 0; i < archive.FileCount; i++)
    {
        if (edits.TryGetValue(i, out var bytes))
        {
            if (!patched.GetFileBytes(i).SequenceEqual(bytes))
                throw new InvalidDataException($"Patched script {i} failed readback.");
        }
        else if (archive.GetEntry(i) != patched.GetEntry(i))
            throw new InvalidDataException($"Unrelated archive entry {i} was modified.");
    }
}
using (var generated = File.OpenRead(output))
    Console.WriteLine($"Phase {phase}: {edits.Count} changed scripts, SHA-256 {Convert.ToHexString(SHA256.HashData(generated))}");
return 0;

static string Stackable(int itemId) => $"stackable/chn_{itemId}.stk";
static PvfToken Number(int value) => new(PvfTokenKind.Int32, value);

bool IsTag(PvfToken token, string name) =>
    token.Kind == PvfTokenKind.Identifier && archive.ResolveString(token.Value) == name;

int Find(List<PvfToken> tokens, string name) =>
    Enumerable.Range(0, tokens.Count).Single(index => IsTag(tokens[index], name));

IEnumerable<int> NpcRows(List<PvfToken> tokens)
{
    var start = Find(tokens, "[NPC]") + 1;
    var length = Find(tokens, "[/NPC]") - start;
    if (length < 0 || length % npcWidth != 0)
        throw new InvalidDataException("Incomplete NPC placement rows.");
    return Enumerable.Range(0, length / npcWidth).Select(row => start + row * npcWidth);
}

void RequireInt(List<PvfToken> tokens, string field, int expected)
{
    if (tokens[Find(tokens, field) + 1] != Number(expected))
        throw new InvalidDataException($"Unexpected {field}, expected {expected}.");
}

static void SetInt(List<PvfToken> tokens, int index, int value) => tokens[index] = Number(value);

void ReplaceList(List<PvfToken> tokens, string field, IReadOnlyList<int> values)
{
    var begin = Find(tokens, field) + 1;
    var end = Find(tokens, "[/item list]");
    if (end < begin || tokens.GetRange(begin, end - begin).Any(token => token.Kind != PvfTokenKind.Int32))
        throw new InvalidDataException("Unreadable NPC shop item list.");
    tokens.RemoveRange(begin, end - begin);
    tokens.InsertRange(begin, values.Select(Number));
}

List<PvfToken> Read(string path)
{
    var index = archive.FindFile(path);
    if (index < 0 || !archive.GetEntry(index).IsScript)
        throw new InvalidDataException($"Missing script: {path}");
    var reader = archive.OpenScript(index);
    var tokens = new List<PvfToken>();
    while (reader.Read(out var token))
        tokens.Add(token);
    return tokens;
}

void Save(string path, List<PvfToken> tokens)
{
    var bytes = new byte[tokens.Count * PvfToken.Size];
    for (var i = 0; i < tokens.Count; i++)
    {
        bytes[i * PvfToken.Size] = (byte)tokens[i].Kind;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * PvfToken.Size + 1), tokens[i].Value);
    }
    var index = archive.FindFile(path);
    if (!archive.GetFileBytes(index).SequenceEqual(bytes))
        edits.Add(index, bytes);
}

static void WriteArchive(string input, string output, Dictionary<int, byte[]> replacements)
{
    var source = File.ReadAllBytes(input);
    var headerBytes = source.AsSpan(0, PvfHeader.Size).ToArray();
    PvfCipher.DecryptSection("HeaD", headerBytes);
    var header = PvfHeader.Read(headerBytes, source.Length);
    var layout = new SectionLayout(header);
    var entries = source.AsSpan(checked((int)layout.FileTableOffset), layout.FileTableLength).ToArray();
    var chunks = source.AsSpan(checked((int)layout.ChunkTableOffset), layout.ChunkTableLength).ToArray();
    PvfCipher.DecryptSection("GRPI", chunks);
    if (BinaryPrimitives.ReadInt32LittleEndian(chunks.AsSpan(chunks.Length - 8)) != header.BodySize)
        throw new InvalidDataException("The archive body has unindexed bytes.");

    using var raw = new MemoryStream();
    foreach (var (index, bytes) in replacements.OrderBy(pair => pair.Key))
    {
        var entry = entries.AsSpan(index * PvfHeader.FileEntrySize, PvfHeader.FileEntrySize);
        BinaryPrimitives.WriteInt32LittleEndian(entry[8..], header.ChunkCount);
        BinaryPrimitives.WriteInt32LittleEndian(entry[12..], checked((int)raw.Length));
        BinaryPrimitives.WriteInt32LittleEndian(entry[16..], bytes.Length);
        raw.Write(bytes);
    }
    using var compressed = new MemoryStream();
    using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        raw.WriteTo(zlib);
    var chunk = compressed.ToArray();
    PvfCipher.DecryptSection("BodY", chunk);

    var expanded = new byte[chunks.Length + PvfHeader.ChunkEntrySize];
    chunks.CopyTo(expanded, 0);
    var newBodySize = checked(header.BodySize + chunk.Length);
    BinaryPrimitives.WriteInt32LittleEndian(expanded.AsSpan(chunks.Length), newBodySize);
    BinaryPrimitives.WriteInt32LittleEndian(expanded.AsSpan(chunks.Length + 4), checked((int)raw.Length));
    BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(32), newBodySize);
    BinaryPrimitives.WriteInt32LittleEndian(headerBytes.AsSpan(36), checked(header.ChunkCount + 1));
    PvfCipher.DecryptSection("HeaD", headerBytes);
    PvfCipher.DecryptSection("GRPI", expanded);

    // Preserve existing name pools, hashes and body chunks, redirecting only the patched script rows.
    using var target = new FileStream(output, FileMode.CreateNew, FileAccess.Write);
    target.Write(headerBytes);
    target.Write(entries);
    target.Write(source.AsSpan(checked((int)layout.HashTableOffset), checked((int)(layout.ChunkTableOffset - layout.HashTableOffset))));
    target.Write(expanded);
    target.Write(source.AsSpan(checked((int)layout.BodyOffset), header.BodySize));
    target.Write(chunk);
    target.Write(source.AsSpan(checked((int)layout.BodyOffset + header.BodySize)));
}
