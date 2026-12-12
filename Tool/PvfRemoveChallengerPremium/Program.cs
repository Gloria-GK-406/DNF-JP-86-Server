using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfRemoveChallengerPremium <input.pvf> <new.pvf>");
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var engine = new Engine(args[0]);

// Only remove entire records. Item 16, premium 29 and the shared images for 56 are unrelated.
foreach (var path in new[] { "etc/premiumlist_new.etc", "etc/premiumlist.etc", "etc/(r)premiumlist.etc" })
{
    var tokens = engine.Read(path);
    int start = UniquePair(tokens, "[type]", 16);
    int end = tokens.FindIndex(start + 2, t => Tag(t, "[type]"));
    if (end < 0) throw new InvalidDataException(path);
    var block = tokens.GetRange(start, end - start);
    UniquePair(block, "[unlimit fatigue]", 1);
    UniquePair(block, "[expire time]", 1189198800);
    if (path == "etc/premiumlist_new.etc") UniquePair(block, "[target item]", 29);
    tokens.RemoveRange(start, block.Count);
    engine.Replace(path, tokens, "remove unlimited fatigue premium 16");
}

{
    const string path = "etc/premiumserviceeffect.etc";
    var tokens = engine.Read(path);
    int start = UniquePair(tokens, "[type]", 16) - 1;
    if (!Tag(tokens[start], "[premium service]") || !Tag(tokens[start + 3], "[main premium image index]")
        || !Number(tokens[start + 4], 20) || !Number(tokens[start + 5], 19)
        || !Tag(tokens[start + 6], "[/premium service]")) throw new InvalidDataException(path);
    tokens.RemoveRange(start, 7);
    UniquePair(tokens, "[type]", 56);
    engine.Replace(path, tokens, "remove premium 16 display only");
}

foreach (string job in new[] { "ft", "gn", "mg", "pr", "sm" })
foreach (string variant in new[] { "", "2" })
{
    var path = $"stackable/cash/seahero_{job}{variant}.stk";
    var tokens = engine.Read(path);
    int start = tokens.FindIndex(t => Tag(t, "[package data]")) + 1;
    int end = tokens.FindIndex(t => Tag(t, "[/package data]"));
    if (start == 0 || end <= start || (end - start) % 2 != 0) throw new InvalidDataException(path);
    int at = Enumerable.Range(0, (end - start) / 2).Select(i => start + 2 * i)
        .Single(i => Number(tokens[i], 29));
    if (!Number(tokens[at + 1], 1)) throw new InvalidDataException(path);
    tokens.RemoveRange(at, 2);
    engine.Replace(path, tokens, "remove item 29 x1 from guaranteed rewards");
}

engine.Write(args[1]);
foreach (var line in engine.Log) Console.WriteLine(line);

static bool Tag(Sym token, string tag) => token.Kind == PvfTokenKind.Identifier && token.Text == tag;
static bool Number(Sym token, int value) => token.Kind == PvfTokenKind.Int32 && token.Value == value;
static int UniquePair(List<Sym> tokens, string field, int value) =>
    Enumerable.Range(0, tokens.Count - 1).Single(i => Tag(tokens[i], field) && Number(tokens[i + 1], value));