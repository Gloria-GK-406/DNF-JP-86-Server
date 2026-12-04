using System.Buffers.Binary;
using System.Security.Cryptography;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;

const string dungeonPath = "dungeon/GTimeSpiral/TimeSpiral.dgn";
const string sourceHash = "A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2";
const string grid = "IIJJMMJJMM\nKKKKKKKKKK\nKKKKKKKKKK\nKKKKKKKKKK\nDDGGDDGGCC";

try
{
    if (args.Length != 2) throw new ArgumentException("Usage: PvfHerasTrialPatch <dev Script.pvf> <new Script.pvf>");
    var input = Path.GetFullPath(args[0]);
    var output = Path.GetFullPath(args[1]);
    if (File.Exists(output)) throw new IOException("Choose a new output file.");
    var source = File.ReadAllBytes(input);
    if (Convert.ToHexString(SHA256.HashData(source)) != sourceHash)
        throw new InvalidDataException("Expected ClientStore content:0.3.3-dev.1 with its audited Heras and MAP declarations.");

    using var archive = PvfArchive.Open(input);
    var entry = archive.FindFile(dungeonPath);
    if (entry < 0) throw new InvalidDataException($"Missing {dungeonPath}.");
    var reader = archive.OpenScript(entry);
    var original = new List<PvfToken>();
    while (reader.Read(out var token)) original.Add(token);
    PvfToken Tag(string value) => original.Single(token =>
        token.Kind == PvfTokenKind.Identifier && archive.ResolveString(token.Value) == value);
    PvfToken Word(string value) => original.First(token =>
        token.Kind == PvfTokenKind.QuotedString && archive.ResolveString(token.Value) == value);
    static PvfToken Integer(int value) => new(PvfTokenKind.Int32, value);

    // Original column-by-column maze. These are references to existing rooms with matching doors.
    int[,] maps =
    {
        { 27100, 27111, 27116, 27105, 27120 },
        { 27101, 27106, 27122, 27101, 27122 },
        { 27103, 27107, 27123, 27117, 27123 },
        { 27102, 27122, 27102, 27122, 27102 },
        { 27104, 27124, 27108, 27118, 27112 },
    };
    var updated = HerasArchiveWriter.AppendGridAndScript(source, entry, grid, offset =>
    {
        List<PvfToken> expanded =
        [
            .. original, Tag("[maze info]"), Tag("[size]"), Integer(5), Integer(5),
            Tag("[greed]"), new(PvfTokenKind.QuotedString, offset),
            Tag("[start map]"), Integer(0), Integer(0), Tag("[/start map]"),
            Tag("[boss map]"), Integer(4), Integer(4), Tag("[/boss map]"),
            Tag("[map specification]"),
        ];
        for (var y = 0; y < 5; y++)
            for (var x = 0; x < 5; x++)
                expanded.AddRange([Word(x == 4 && y == 4 ? "boss" : "map"), Integer(x), Integer(y), Integer(maps[y, x])]);
        expanded.Add(Tag("[/map specification]"));
        var script = new byte[expanded.Count * PvfToken.Size];
        for (var i = 0; i < expanded.Count; i++)
        {
            script[i * PvfToken.Size] = (byte)expanded[i].Kind;
            BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(i * PvfToken.Size + 1), expanded[i].Value);
        }
        return script;
    });

    var temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try
    {
        using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            file.Write(updated.Bytes);
        using (var patched = PvfArchive.Open(temporary))
        {
            if (patched.FileCount != archive.FileCount || patched.ChunkCount != archive.ChunkCount + 1
                || patched.ResolveString(updated.GridOffset) != grid
                || !patched.GetFileBytes(entry).SequenceEqual(updated.Script))
                throw new InvalidDataException("Heras trial archive did not round-trip.");
            for (var i = 0; i < archive.FileCount; i++)
                if (i != entry && archive.GetEntry(i) != patched.GetEntry(i))
                    throw new InvalidDataException($"Unexpected archive entry change at {i}.");
        }
        File.Move(temporary, output);
    }
    finally
    {
        File.Delete(temporary);
    }
    Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(updated.Bytes))}  {output}");
    return 0;
}
catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
