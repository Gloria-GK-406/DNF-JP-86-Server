using Dfo.Pvf;
using Dfo.Pvf.Container;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfCardGameDefinitionSource(PvfArchiveProvider provider) : ICardGameDefinitionSource
{
    private const string Path = "event/chn_event/chn_cardgame.evt";

    public CardGameDefinition Read()
    {
        try { return ReadArchive(); }
        catch (PvfFormatException ex) { throw new InvalidDataException("活动卡牌 PVF 无法解析。", ex); }
    }

    private CardGameDefinition ReadArchive()
    {
        var archive = provider.Archive;
        var definition = PvfDocument.Open(archive, Path);
        var itemPaths = PvfListFile.Paths(archive, "stackable/stackable.lst", PvfListDuplicates.First, prefix: "stackable/");
        var groups = definition.Sections.Where(s => s.Name == "[card info]").ToArray();
        Require(groups.Length == 4, "expected four card groups");
        var cards = new Dictionary<int, EventPlayingCard>();
        for (var grade = 0; grade < groups.Length; grade++)
        {
            var row = PvfField.Int32List(groups[grade].Name).Decode(archive, groups[grade].Values, Path);
            Require(row.Count == 12 && row[0] == grade, "invalid card group");
            var types = new HashSet<int>();
            foreach (var id in row.Skip(1))
            {
                Require(itemPaths.TryGetValue(id, out var itemPath), $"missing card {id}");
                var tcg = PvfDocument.Open(archive, itemPath!).Sections
                    .SkipWhile(s => s.Name != "[tcg]").Skip(1).TakeWhile(s => s.Name != "[/tcg]").ToArray();
                int ReadCard(string field) => PvfField.Int32(field).Decode(archive,
                    tcg.SingleOrDefault(x => x.Name == field)?.Values ?? [], itemPath!);
                var type = ReadCard("[type]");
                var power = ReadCard("[lp]");
                Require(type is >= 0 and <= 10 && power > 0 && types.Add(type)
                    && cards.TryAdd(id, new(id, grade, type, power)), $"invalid card {id}");
            }
        }

        var opponents = definition.Read(PvfField.Int32List("[npc level]"));
        var weights = definition.Read(PvfField.Int32List("[card compound rate]"));
        Require(opponents.Count == 30 && weights.Count == 20, "invalid opponent or compound table");
        var opponentGrades = new int[5][];
        var upgrade = new int[4];
        for (var i = 0; i < opponentGrades.Length; i++)
        {
            var row = opponents.Skip(i * 6).Take(6).ToArray();
            Require(row[0] == i && row[1] == 5 && row.Skip(2).All(value => value is >= 0 and <= 5)
                && row.Skip(2).Sum() == 5, "invalid opponent deck");
            opponentGrades[i] = [.. row.Skip(2).SelectMany((count, grade) => Enumerable.Repeat(grade, count))];
        }
        for (var i = 0; i < upgrade.Length; i++)
        {
            var row = weights.Skip(i * 5).Take(5).ToArray();
            Require(row[0] == i && row.Skip(1).All(w => w is >= 0 and <= 10_000) && row.Skip(1).Sum() == 10_000
                && row.Skip(1).Take(i).All(w => w == 0) && row.Skip(i + 3).All(w => w == 0), "invalid compound weight row");
            upgrade[i] = i < upgrade.Length - 1 ? row[i + 2] : 0;
        }

        var rewards = definition.Read(PvfField.Tokens("[reward]"));
        Require(rewards.Count == 50, "expected ten reward rows");
        var result = new CardGameReward[10];
        for (var i = 0; i < result.Length; i++)
        {
            var row = rewards.Skip(i * 5).Take(5).ToArray();
            Require(row[0].Value == i && row[1].IsString
                && row.Where((_, j) => j != 1).All(x => x.Kind == PvfTokenKind.Int32), "invalid reward row");
            var kind = archive.ResolveString(row[1].Value);
            var difficulty = Array.IndexOf(new[] { "easy", "normal", "expert", "master", "slayer" }, kind);
            var category = kind switch
            {
                "compound" => CardGameRewardKind.Compound,
                "dailywin" => CardGameRewardKind.DailyWin,
                "attendance" => CardGameRewardKind.Attendance,
                "special" => CardGameRewardKind.Special,
                _ when difficulty >= 0 => CardGameRewardKind.DifficultyWin,
                _ => throw new InvalidDataException($"{Path}: invalid reward kind '{kind}'."),
            };
            Require(row[2].Value > 0 && itemPaths.ContainsKey(row[3].Value) && row[4].Value > 0, "invalid reward");
            result[i] = new(category, difficulty, row[2].Value, row[3].Value, row[4].Value);
        }
        var npcs = PvfListFile.Paths(archive, "npc/npc.lst", PvfListDuplicates.First, prefix: "npc/");
        Require(npcs.TryGetValue(CardGameEntrance.NativeNpcId, out var npc), "missing card game NPC");
        var roles = PvfDocument.Open(archive, npc!).Read(PvfField.Tokens("[role]")).Where(token => token.IsString)
            .Select(token => archive.ResolveString(token.Value)).ToHashSet();
        Require(roles.Contains("[card game]") && roles.Contains("[card game compound]"), "NPC has no card game roles");
        return new(cards, opponentGrades, upgrade, result);
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException($"{Path}: {message}.");
    }
}
