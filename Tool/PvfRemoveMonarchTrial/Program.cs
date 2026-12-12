using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfRemoveMonarchTrial <input.pvf> <new.pvf>");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var engine = new Engine(args[0]);
const string path = "etc/cerashop.etc";
var tokens = engine.Read(path);
int start = tokens.FindIndex(t => t.Kind == PvfTokenKind.Identifier && t.Text == "[premium]") + 1;
int end = tokens.FindIndex(start, t => t.Kind == PvfTokenKind.Identifier);
const int width = 9;
if (start == 0 || end <= start || tokens[end].Text != "[/premium]" || (end - start) % width != 0)
    throw new InvalidDataException("Unexpected premium catalog layout.");

int row = Enumerable.Range(0, (end - start) / width).Select(i => start + i * width)
    .Single(i => tokens[i].SameAs(Sym.Int(100043)));
int[] prefix = [100043, 35, 1, 0, 0, 1];
if (!tokens.GetRange(row, prefix.Length).SequenceEqual(prefix.Select(Sym.Int))
    || !tokens[row + 6].IsString || tokens[row + 6].Text != "霸王之契约"
    || !tokens[row + 7].SameAs(Sym.Int(99)) || !tokens[row + 8].SameAs(Sym.Int(50009)))
    throw new InvalidDataException("Expected the 1 Cera trial row for item 35.");

tokens.RemoveRange(row, width);
engine.Replace(path, tokens, "remove only premium listing 100043");
engine.Write(args[1]);
foreach (var line in engine.Log) Console.WriteLine(line);
