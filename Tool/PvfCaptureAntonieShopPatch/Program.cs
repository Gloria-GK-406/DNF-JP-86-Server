using System.Text;
using PvfPackageContentRepair;

if (args is not [var source, var output])
{
    Console.Error.WriteLine("Usage: PvfCaptureAntonieShopPatch <source.pvf> <new.pvf>");
    return 2;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string shopPath = "itemshop/event_npc_antony.shp";
const string rewardDirectory = "stackable/event/chn_event_20141230_antoni/";
(int Id, string File, int Eggs)[] stock =
[
    (10004537, "chn_dragon_10004537.stk", 100),
    (10004538, "chn_level_up_1to40_10004538.stk", 120),
    (10004539, "chn_level_up_41to69_10004539.stk", 180),
    (10004540, "chn_level_up_70to79_10004540.stk", 250),
    (10004541, "chn_level_up_80to84_10004541.stk", 310),
];

using var patch = new Engine(source);
var shop = patch.Read(shopPath);
var owner = TagIndex(shop, "[NPC]");
var list = TagIndex(shop, "[item list]");
if (!shop[owner + 1].SameAs(Sym.Int(3018)) || TagIndex(shop, "[/item list]") != list + 1)
    throw new InvalidDataException("Expected the original empty Golden Egg Jar shop.");

foreach (var reward in stock)
{
    var item = patch.Read(rewardDirectory + reward.File);
    var price = TagIndex(item, "[need material]");
    if (TagIndex(item, "[/need material]") != price + 3
        || !item[price + 1].SameAs(Sym.Int(10004568)) || !item[price + 2].SameAs(Sym.Int(reward.Eggs)))
        throw new InvalidDataException($"Unexpected egg price for item {reward.Id}.");
}

shop.InsertRange(list + 1, stock.Select(product => Sym.Int(product.Id)));
patch.Replace(shopPath, shop, "Restore stock with explicit Antonie egg prices");
patch.Write(output);
foreach (var line in patch.Log)
    Console.WriteLine(line);
return 0;

static int TagIndex(IReadOnlyList<Sym> tokens, string tag) => Enumerable.Range(0, tokens.Count)
    .Single(index => tokens[index].IsString && tokens[index].Text == tag);
