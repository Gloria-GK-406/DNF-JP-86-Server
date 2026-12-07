using System.Text;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2)
    throw new ArgumentException("Usage: PvfGrowthEquipmentOrderPatch <source.pvf> <new.pvf>");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var engine = new Engine(args[0]);
var items = engine.Archive.ReadList("stackable/stackable.lst").Paths();
var equipment = engine.Archive.ReadList("equipment/equipment.lst").Paths();
var durationPath = "stackable/" + items[10002509];
var duration = engine.Read(durationPath);
var pairs = IntegerBlock(duration, "[stackable action pair indexes]").Chunk(2).ToArray();
var starters = Enumerable.Range(100330502, 28).ToArray();
var permanent = Enumerable.Range(100330538, 28).ToArray();
if (pairs.Length != starters.Length || pairs.Any(pair => pair.Length != 2)
    || !pairs.Select(pair => pair[0]).SequenceEqual(starters)
    || !pairs.Select(pair => pair[1]).SequenceEqual(permanent))
    throw new InvalidDataException("Unexpected growth equipment mapping.");

var couponPath = "stackable/" + items[10002508];
var coupon = engine.Read(couponPath);
const string targetList = "[stackable action limit index]";
var formerList = coupon.Any(token => IsTag(token, targetList)) ? targetList : "[reinforcement usable item list]";
if (!IntegerBlock(coupon, formerList).SequenceEqual(starters))
    throw new InvalidDataException("Unexpected growth strengthening coupon targets.");
var listStart = TagIndex(coupon, formerList);
coupon[listStart] = engine.Tag(targetList);
for (var i = 0; i < permanent.Length; i++)
    coupon[listStart + 1 + i] = Sym.Int(permanent[i]);
coupon[listStart + 1 + permanent.Length] = engine.Tag("[/stackable action limit index]");
SetExplain(coupon, "仅适用于已转换为永久的灵跃武器。使用后将强化等级设为 +11。");
engine.Replace(couponPath, coupon, "Limit the +11 coupon to the paired permanent weapons.");

SetExplain(duration, "选择一件期限灵跃武器并转为永久。使用时保留其当前强化等级。");
engine.Replace(durationPath, duration, "Describe the permanent-first order.");

foreach (var id in permanent)
{
    var path = "equipment/" + equipment[id];
    var tokens = engine.Read(path);
    var (start, end) = Block(tokens, "[impossible contents]");
    var restrictions = tokens.GetRange(start, end - start);
    if (!restrictions.Any(token => token.Kind == PvfTokenKind.QuotedString && token.Text == "amplify upgrade"))
        throw new InvalidDataException($"Expected a separate amplification restriction on {path}.");
    var upgrade = Enumerable.Range(start, end - start)
        .Single(index => tokens[index].Kind == PvfTokenKind.QuotedString && tokens[index].Text == "upgrade");
    tokens.RemoveAt(upgrade);
    engine.Replace(path, tokens, "Enable reinforcement on the permanent weapon.");
}

engine.Write(args[1]);
foreach (var line in engine.Log) Console.WriteLine(line);

static bool IsTag(Sym token, string name) => token.Kind == PvfTokenKind.Identifier && token.Text == name;

static int TagIndex(List<Sym> tokens, string name) =>
    Enumerable.Range(0, tokens.Count).Single(index => IsTag(tokens[index], name));

static (int Start, int End) Block(List<Sym> tokens, string name)
{
    var start = TagIndex(tokens, name) + 1;
    var end = TagIndex(tokens, "[/" + name[1..]);
    if (end < start) throw new InvalidDataException($"Unexpected block {name}.");
    return (start, end);
}

static IEnumerable<int> IntegerBlock(List<Sym> tokens, string name)
{
    var (start, end) = Block(tokens, name);
    return tokens.GetRange(start, end - start).Select(token => token.Kind == PvfTokenKind.Int32
        ? token.Value : throw new InvalidDataException($"Unexpected token in {name}."));
}

static void SetExplain(List<Sym> tokens, string text)
{
    var index = TagIndex(tokens, "[explain]") + 1;
    if (tokens[index].Kind != PvfTokenKind.QuotedString)
        throw new InvalidDataException("Expected an equipment coupon description.");
    tokens[index] = new Sym(PvfTokenKind.QuotedString, 0, Wide: true, WideText: text);
}
