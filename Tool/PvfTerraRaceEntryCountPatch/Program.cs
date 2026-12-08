using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args is not [var input, var output])
{
    Console.Error.WriteLine("Usage: PvfTerraRaceEntryCountPatch <source.pvf> <new.pvf>");
    return 2;
}
if (File.Exists(output))
    throw new IOException("The destination PVF must be a new file.");

const string path = "etc/dungeonetc/dungeonincountinfo.etc";
const int dungeon = 3524;
const int dailyEntries = 1;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var patch = new Engine(input);
var content = patch.Read(path);
var account = content.FindIndex(token => IsTag(token, "[account dungeon incount info]"));
var accountEnd = content.FindIndex(token => IsTag(token, "[/account dungeon incount info]"));
var ordinary = content.FindIndex(token => IsTag(token, "[dungeon incount info]"));
var ordinaryEnd = content.FindIndex(token => IsTag(token, "[/dungeon incount info]"));
if (account < 0 || accountEnd <= account || ordinary < 0 || ordinaryEnd <= ordinary)
    throw new InvalidDataException("The PVF does not contain both dungeon entry count sections.");

if (!Enumerable.Range(account + 1, accountEnd - account - 1).Any(i => content[i].SameAs(Sym.Int(dungeon))
        && i + 1 < accountEnd && content[i + 1].SameAs(Sym.Int(dailyEntries))))
    throw new InvalidDataException("The expected Terra Race account quota was not found.");
if (content.Skip(ordinary + 1).Take(ordinaryEnd - ordinary - 1).Any(token => token.SameAs(Sym.Int(dungeon))))
    throw new InvalidDataException("The ordinary entry count section already contains Terra Race.");

content.InsertRange(ordinary + 1, [Sym.Int(0), Sym.Int(dungeon), Sym.Int(dailyEntries), Sym.Int(0)]);
patch.Replace(path, content, "Show the Terra Race daily cap in the native NPC panel.");
patch.Write(output);
return 0;

static bool IsTag(Sym token, string tag) =>
    token.Kind == PvfTokenKind.Identifier && token.Text.Equals(tag, StringComparison.OrdinalIgnoreCase);