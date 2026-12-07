using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;

const string ScriptPath = "event/chn_event/chn_hotdeal.evt";
const int HeartItemId = 490003226;
if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: PvfHotDealSchedulePatch <source.pvf> <host-appsettings.json> <new.pvf>");
    return 2;
}

var source = File.ReadAllBytes(args[0]);
using var archive = PvfArchive.Open(args[0]);
var entry = archive.FindFile(ScriptPath);
var original = archive.OpenScript(entry);
if (!original.Read(out var begin) || begin.Kind != PvfTokenKind.Identifier || archive.ResolveString(begin.Value) != "[goods list]")
    throw new InvalidDataException("Hot Deal script is missing its goods list.");
var end = default(PvfToken);
while (original.Read(out var token)) end = token;
if (end.Kind != PvfTokenKind.Identifier || archive.ResolveString(end.Value) != "[/goods list]")
    throw new InvalidDataException("Hot Deal script is missing its goods list terminator.");

using var config = JsonDocument.Parse(File.ReadAllText(args[1]), new JsonDocumentOptions
{
    AllowTrailingCommas = true,
    CommentHandling = JsonCommentHandling.Skip,
});
var deals = config.RootElement.GetProperty("HotDeal");
if (!deals.GetProperty("Enabled").GetBoolean() || !deals.GetProperty("NativePanelEnabled").GetBoolean())
    throw new InvalidDataException("The supplied host configuration must enable Hot Deal and its native panel.");
var offers = deals.GetProperty("Offers").Deserialize<Offer[]>() ?? [];
Array.Sort(offers, (left, right) => left.StartsAt.CompareTo(right.StartsAt));
if (offers.Length == 0) throw new InvalidDataException("The supplied configuration contains no offers.");

var times = new List<string>();
var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
var rows = new List<Row>();
var stringBytes = 0;
var previousEnd = DateTimeOffset.UnixEpoch;
foreach (var offer in offers)
{
    if (offer.StartsAt < previousEnd || offer.EndsAt <= offer.StartsAt
        || offer.StartsAt.Ticks % TimeSpan.TicksPerSecond != 0 || offer.EndsAt.Ticks % TimeSpan.TicksPerSecond != 0
        || offer.ItemId <= 0 || offer.Quantity <= 0 || offer.Hearts <= 0 || offer.Stock <= 0)
        throw new InvalidDataException("Hot Deal offers require non-overlapping integral-second windows and positive sale terms.");
    rows.Add(new(Offset(offer.StartsAt), Offset(offer.EndsAt), offer));
    previousEnd = offer.EndsAt;
}

var updated = PvfStringScriptWriter.Append(source, entry, string.Join('\0', times), baseOffset =>
{
    var script = new byte[checked((2 + rows.Count * 7) * PvfToken.Size)];
    var index = 0;
    Write(begin.Kind, begin.Value);
    foreach (var row in rows)
    {
        Write(PvfTokenKind.QuotedString, checked(baseOffset + row.StartOffset));
        Write(PvfTokenKind.QuotedString, checked(baseOffset + row.EndOffset));
        Write(PvfTokenKind.Int32, HeartItemId);
        Write(PvfTokenKind.Int32, row.Offer.Hearts);
        Write(PvfTokenKind.Int32, row.Offer.ItemId);
        Write(PvfTokenKind.Int32, row.Offer.Quantity);
        Write(PvfTokenKind.Int32, row.Offer.Stock);
    }
    Write(end.Kind, end.Value);
    return script;

    void Write(PvfTokenKind kind, int value)
    {
        script[index] = (byte)kind;
        BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(index + 1), value);
        index += PvfToken.Size;
    }
}, wide: false);

using (var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write, FileShare.None))
    output.Write(updated.Bytes);
using var patched = PvfArchive.Open(args[2]);
var patchedEntry = patched.FindFile(ScriptPath);
if (patchedEntry != entry || !patched.GetFileBytes(patchedEntry).SequenceEqual(updated.Script)
    || offsets.Any(pair => patched.ResolveString(updated.StringOffset + pair.Value) != pair.Key))
    throw new InvalidDataException("The rewritten script did not round-trip.");
Console.WriteLine($"{rows.Count} Hot Deal offers, SHA-256 {Convert.ToHexString(SHA256.HashData(updated.Bytes))}");
return 0;

int Offset(DateTimeOffset date)
{
    var value = date.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    if (offsets.TryGetValue(value, out var offset)) return offset;
    offset = checked(stringBytes * 2);
    stringBytes = checked(stringBytes + Encoding.UTF8.GetByteCount(value) + 1);
    offsets.Add(value, offset);
    times.Add(value);
    return offset;
}

internal sealed record Offer(DateTimeOffset StartsAt, DateTimeOffset EndsAt, int ItemId, int Quantity, int Hearts, int Stock);
internal sealed record Row(int StartOffset, int EndOffset, Offer Offer);
