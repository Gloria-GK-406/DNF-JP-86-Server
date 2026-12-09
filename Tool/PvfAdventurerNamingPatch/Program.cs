using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;

const string EventPath = "event/adventurermaker.evt";
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: PvfAdventurerNamingPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var source = File.ReadAllBytes(args[0]);
using var original = PvfArchive.Open(args[0]);
var file = original.FindFile(EventPath);
if (file < 0 || !original.GetEntry(file).IsScript)
    throw new InvalidDataException($"Missing {EventPath} script.");

var old = ReadNamingRow(original, file);
if (old.Lines is not [{ Band: 0 } neutral])
    throw new InvalidDataException("The 0-year row must contain only its original band-0 dialogue.");

var script = original.GetFileBytes(file);
var insertAt = checked(old.EndIndex * PvfToken.Size);
var updated = new byte[checked(script.Length + 4 * PvfToken.Size)];
script[..insertAt].CopyTo(updated);
for (var band = 1; band <= 2; band++)
{
    var offset = insertAt + (band - 1) * 2 * PvfToken.Size;
    WriteToken(updated.AsSpan(offset), PvfTokenKind.Int32, band);
    WriteToken(updated.AsSpan(offset + PvfToken.Size), PvfTokenKind.QuotedString, neutral.Text);
}
script[insertAt..].CopyTo(updated.AsSpan(insertAt + 4 * PvfToken.Size));
var patched = PvfStringScriptWriter.ReplaceScript(source, file, updated);
using (var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write, FileShare.None))
    output.Write(patched);

using var result = PvfArchive.Open(args[1]);
if (result.FindFile(EventPath) != file || result.FileCount != original.FileCount
    || !result.GetFileBytes(file).SequenceEqual(updated))
    throw new InvalidDataException("The naming script did not round-trip.");
var rows = ReadNamingRow(result, file).Lines;
if (!rows.SequenceEqual(new[] { neutral, (1, neutral.Text), (2, neutral.Text) }))
    throw new InvalidDataException("The three naming dialogue bands did not round-trip.");
for (var i = 0; i < original.FileCount; i++)
{
    if (i != file && !original.GetEntry(i).Equals(result.GetEntry(i)))
        throw new InvalidDataException($"The patch unexpectedly changed file entry {i}.");
}
Console.WriteLine($"{EventPath}: 0-year bands 1 and 2 now reference its existing band-0 dialogue; SHA-256 {Convert.ToHexString(SHA256.HashData(patched))}");
return 0;

static void WriteToken(Span<byte> bytes, PvfTokenKind kind, int value)
{
    bytes[0] = (byte)kind;
    BinaryPrimitives.WriteInt32LittleEndian(bytes[1..], value);
}

static (int EndIndex, List<(int Band, int Text)> Lines) ReadNamingRow(PvfArchive archive, int file)
{
    if (archive.GetFileBytes(file).Length % PvfToken.Size != 0)
        throw new InvalidDataException("The EVT contains a partial token.");
    List<PvfToken> tokens = [];
    var reader = archive.OpenScript(file);
    while (reader.Read(out var token))
        tokens.Add(token);
    var sections = Enumerable.Range(0, tokens.Count).Where(i => IsTag(i, "[adventurer info]")).ToArray();
    if (sections.Length != 1)
        throw new InvalidDataException("Expected one [adventurer info] section.");
    var end = tokens.FindIndex(sections[0] + 1, item =>
        item.Kind == PvfTokenKind.Identifier && archive.ResolveString(item.Value) == "[/adventurer info]");
    if (end < 0)
        throw new InvalidDataException("Unterminated [adventurer info].");

    (int EndIndex, List<(int Band, int Text)> Lines)? naming = null;
    for (var i = sections[0] + 1; i < end;)
    {
        var close = tokens.FindIndex(i + 1, item =>
            item.Kind == PvfTokenKind.Identifier && archive.ResolveString(item.Value) == "[/level]");
        if (!IsTag(i, "[level]") || close <= i + 6 || close >= end
            || !tokens.GetRange(i + 1, 6).All(item => item.Kind == PvfTokenKind.Int32))
            throw new InvalidDataException("Unexpected age row shape.");
        if (tokens[i + 1].Value == 0 || tokens[i + 2].Value == 0)
        {
            if (naming is not null || tokens[i + 1].Value != 0 || tokens[i + 2].Value != 0 || close < i + 13
                || !tokens.GetRange(i + 7, 3).All(item => item.Kind == PvfTokenKind.QuotedString)
                || tokens[i + 10] is not { Kind: PvfTokenKind.Int32, Value: 0 })
                throw new InvalidDataException("Unexpected age-0 dialogue row.");
            List<(int Band, int Text)> lines = [];
            for (var j = i + 11; j < close; j += 2)
            {
                if (j + 1 >= close || tokens[j] is not { Kind: PvfTokenKind.Int32, Value: >= 0 and <= 2 }
                    || tokens[j + 1].Kind != PvfTokenKind.QuotedString
                    || string.IsNullOrWhiteSpace(archive.ResolveString(tokens[j + 1].Value)))
                    throw new InvalidDataException("Unexpected age-0 dialogue pair.");
                lines.Add((tokens[j].Value, tokens[j + 1].Value));
            }
            naming = (close, lines);
        }
        i = close + 1;
    }
    return naming ?? throw new InvalidDataException("Missing age-0 row.");

    bool IsTag(int index, string tag) =>
        tokens[index].Kind == PvfTokenKind.Identifier && archive.ResolveString(tokens[index].Value) == tag;
}
