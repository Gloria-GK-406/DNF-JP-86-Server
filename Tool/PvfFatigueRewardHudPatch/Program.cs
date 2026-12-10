using System.Text;
using Dfo.Pvf.Tokens;
using PvfPackageContentRepair;

if (args.Length != 2 || File.Exists(args[1]))
    throw new ArgumentException("Usage: PvfFatigueRewardHudPatch <source.pvf> <new-output.pvf>");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
const string path = "ui/event/informationbuttoninfo.evn";
const int fatigueRewardButton = 66;
using var engine = new Engine(args[0]);
var tokens = engine.Read(path);
if (tokens.Count == 0 || tokens[^1].Text != "[/info]")
    throw new InvalidDataException("Unexpected information button table format.");

var definitions = Enumerable.Range(0, tokens.Count - 2)
    .Where(i => tokens[i].Text == "[info]" && tokens[i + 1].Text == "[id]"
        && tokens[i + 2].Kind == PvfTokenKind.Int32)
    .ToDictionary(i => tokens[i + 2].Value);
if (definitions.ContainsKey(fatigueRewardButton))
    throw new InvalidDataException("The source already defines button 66.");

// The shipped generic activity button (44) supplies an existing three-frame HUD image.
var generic = definitions[44];
if (tokens[generic + 3].Text != "[imageStartIndex]" || tokens[generic + 4].Kind != PvfTokenKind.Int32)
    throw new InvalidDataException("Generic activity button 44 has no image index.");
var imageStart = tokens[generic + 4];

tokens.AddRange([
    engine.Tag("[info]"),
    engine.Tag("[id]"),
    Sym.Int(fatigueRewardButton),
    engine.Tag("[imageStartIndex]"),
    imageStart,
    engine.Tag("[tooltip]"),
    engine.Str(PvfTokenKind.QuotedString, "enable"),
    new(PvfTokenKind.QuotedString, 0, Wide: true, WideText: "疲劳累计领奖"),
    engine.Tag("[/info]"),
]);
engine.Replace(path, tokens, "Add the native fatigue reward HUD button and reuse generic activity artwork.");
engine.Write(args[1]);
foreach (var line in engine.Log)
    Console.WriteLine(line);
