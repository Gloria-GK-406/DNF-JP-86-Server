using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;

const string EventPath = "event/adventurermaker.evt";
const string ClearScore = "[mini game max clear score]";
const string ClientScore = "[mini game max coin at a time]";
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfAdventurerFishingPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var source = File.ReadAllBytes(args[0]);
using var original = PvfArchive.Open(args[0]);
var file = original.FindFile(EventPath);
if (file < 0 || !original.GetEntry(file).IsScript)
    throw new InvalidDataException($"Missing {EventPath} script.");

var layout = ReadCaps(original, file);
if (layout.Client is not null)
    throw new InvalidDataException($"The source already contains {ClientScore}; refusing to change it.");

// Keep the original clear-score token for server readers; A21's HUD clamp uses a separate tag.
var script = original.GetFileBytes(file).ToArray();
var insertAt = checked((layout.ClearIndex + 2) * PvfToken.Size);
var additionSize = 2 * PvfToken.Size;
var patched = PvfStringScriptWriter.Append(source, file, ClientScore, offset =>
{
    var updated = new byte[checked(script.Length + additionSize)];
    script.AsSpan(0, insertAt).CopyTo(updated);
    WriteToken(updated.AsSpan(insertAt), PvfTokenKind.Identifier, offset);
    WriteToken(updated.AsSpan(insertAt + PvfToken.Size), PvfTokenKind.Int32, layout.Clear);
    script.AsSpan(insertAt).CopyTo(updated.AsSpan(insertAt + additionSize));
    return updated;
}, wide: false);

using (var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write, FileShare.None))
    output.Write(patched.Bytes);

using var result = PvfArchive.Open(args[1]);
if (result.FindFile(EventPath) != file || result.FileCount != original.FileCount
    || !result.GetFileBytes(file).SequenceEqual(patched.Script)
    || result.ResolveString(patched.StringOffset) != ClientScore)
    throw new InvalidDataException("The fishing script did not round-trip.");

var resultCaps = ReadCaps(result, file);
if (resultCaps.Clear != layout.Clear || resultCaps.Client != layout.Clear)
    throw new InvalidDataException("The persisted score caps do not match the original clear-score rule.");

for (var i = 0; i < original.FileCount; i++)
{
    if (i != file && !original.GetEntry(i).Equals(result.GetEntry(i)))
        throw new InvalidDataException($"The patch unexpectedly changed file entry {i}.");
}

Console.WriteLine($"{EventPath}: added {ClientScore} {layout.Clear}, SHA-256 {Convert.ToHexString(SHA256.HashData(patched.Bytes))}");
return 0;

static void WriteToken(Span<byte> bytes, PvfTokenKind kind, int value)
{
    bytes[0] = (byte)kind;
    BinaryPrimitives.WriteInt32LittleEndian(bytes[1..], value);
}

static (int ClearIndex, int Clear, int? Client) ReadCaps(PvfArchive archive, int file)
{
    var bytes = archive.GetFileBytes(file);
    if (bytes.Length % PvfToken.Size != 0)
        throw new InvalidDataException("The EVT contains a partial token.");

    List<PvfToken> tokens = [];
    var script = archive.OpenScript(file);
    while (script.Read(out var token))
        tokens.Add(token);

    var clearIndex = -1;
    var clear = 0;
    int? client = null;
    for (var i = 0; i < tokens.Count; i++)
    {
        if (tokens[i].Kind != PvfTokenKind.Identifier)
            continue;
        var name = archive.ResolveString(tokens[i].Value);
        if (name is not (ClearScore or ClientScore))
            continue;

        if (i + 1 == tokens.Count || tokens[i + 1].Kind != PvfTokenKind.Int32 || tokens[i + 1].Value <= 0
            || (i + 2 < tokens.Count && tokens[i + 2].Kind != PvfTokenKind.Identifier))
            throw new InvalidDataException($"{name} must have a single positive integer value.");

        if (name == ClearScore && clearIndex == -1)
        {
            clearIndex = i;
            clear = tokens[i + 1].Value;
        }
        else if (name == ClientScore && client is null)
        {
            client = tokens[i + 1].Value;
        }
        else
        {
            throw new InvalidDataException($"Duplicate {name} token.");
        }
    }
    if (clearIndex < 0)
        throw new InvalidDataException($"Missing {ClearScore} in source EVT.");
    return (clearIndex, clear, client);
}
