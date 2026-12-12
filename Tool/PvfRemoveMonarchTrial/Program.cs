using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2 && !(args.Length == 3 && args[2] == "--remaining"))
    throw new ArgumentException("Usage: PvfRemoveMonarchTrial <input.pvf> <new.pvf> [--remaining]");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var engine = new Engine(args[0]);
const string path = "etc/cerashop.etc";
var tokens = engine.Read(path);
int start = tokens.FindIndex(t => t.Kind == PvfTokenKind.Identifier && t.Text == "[premium]") + 1;
int end = tokens.FindIndex(start, t => t.Kind == PvfTokenKind.Identifier);
const int width = 9;
if (start == 0 || end <= start || tokens[end].Text != "[/premium]" || (end - start) % width != 0)
    throw new InvalidDataException("Unexpected premium catalog layout.");

var rows = Enumerable.Range(0, (end - start) / width).Select(i => start + i * width).ToArray();
var removals = new List<int>();
if (args.Length == 2)
{
    SelectTrial(100043, 35, 1, "霸王之契约", 50009, 100039, 31);
}
else
{
    // The Lethe placeholder has no regular offer in this catalog.
    SelectTrial(100061, 47, 1000, "达人之契约", 50010, 100058, 44);
    SelectTrial(100122, 137, 780, "1个", 50012, 100205, 193);
    SelectTrial(102232, 10000387, 1000, "晶之契约 (Fake)", 50019, 102234, 10000389);
    SelectTrial(292735, 2660408, 1, "成长之契约", 50016, 292736, 2660409);
}

foreach (int row in removals.OrderDescending()) tokens.RemoveRange(row, width);
engine.Replace(path, tokens, $"remove {removals.Count} premium listings with regular alternatives");
engine.Write(args[1]);
foreach (var line in engine.Log) Console.WriteLine(line);

void SelectTrial(int product, int item, int price, string label, int code, int regularProduct, int regularItem)
{
    int regular = rows.Single(i => tokens[i].SameAs(Sym.Int(regularProduct)));
    if (!tokens[regular + 1].SameAs(Sym.Int(regularItem))
        || !tokens[regular + 7].SameAs(Sym.Int(0)) || !tokens[regular + 8].SameAs(Sym.Int(0)))
        throw new InvalidDataException($"Unexpected regular offer {regularProduct}.");

    int row = rows.Single(i => tokens[i].SameAs(Sym.Int(product)));
    int[] prefix = [product, item, 1, 0, 0, price];
    if (!tokens.GetRange(row, prefix.Length).SequenceEqual(prefix.Select(Sym.Int))
        || !tokens[row + 6].IsString || tokens[row + 6].Text != label
        || !tokens[row + 7].SameAs(Sym.Int(99)) || !tokens[row + 8].SameAs(Sym.Int(code)))
        throw new InvalidDataException($"Unexpected premium listing {product}.");
    removals.Add(row);
}
