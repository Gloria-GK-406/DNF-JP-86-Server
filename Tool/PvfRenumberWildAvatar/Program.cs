using System.Security.Cryptography;
using System.Text;
using PvfPackageContentRepair;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfRenumberWildAvatar <cera-no16.pvf> <new.pvf>");

// The catalog audit for this exact base verified 5308-5312 are free across all categories.
using (var input = File.OpenRead(args[0]))
    if (Convert.ToHexString(SHA256.HashData(input)) != "B2F87E5B6713BE40F5B5CC837DA90D753F712AD87A76106C85A73FC05AD6AA81")
        throw new InvalidDataException("Expected content 0.3.3-dev.1-cera-no16.1. Recheck available IDs before rebasing.");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var engine = new Engine(args[0]);
const string path = "etc/cerashop.etc";
var tokens = engine.Read(path);
int[] wild = [52, 55, 53, 54, 56];
int[] ghosts = [10008024, 10008023, 10008022, 10008027, 10008026];
for (int i = 0; i < wild.Length; i++)
{
    var matches = Enumerable.Range(0, tokens.Count - 1)
        .Where(j => tokens[j].SameAs(Sym.Int(5129 + i))).ToArray();
    _ = matches.Single(j => tokens[j + 1].SameAs(Sym.Int(ghosts[i])));
    int index = matches.Single(j => tokens[j + 1].SameAs(Sym.Int(wild[i])));
    tokens[index] = Sym.Int(5308 + i);
}
engine.Replace(path, tokens, "renumber only wild avatar products 5129-5133 to 5308-5312");
engine.Write(args[1]);
foreach (var line in engine.Log) Console.WriteLine(line);
