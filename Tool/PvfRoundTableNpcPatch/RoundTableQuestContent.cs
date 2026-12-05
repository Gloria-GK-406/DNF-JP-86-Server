using Dfo.Pvf.Tokens;
using Dfo.Server.Data.World;
using PvfPackageContentRepair;

internal static class RoundTableQuestContent
{
    private const string IndexPath = "n_quest/quest.lst";
    private const string Directory = "event/chn_20160927_knightdungeon/";

    internal static void Apply(Engine patch)
    {
        var list = patch.Read(IndexPath);
        var rows = list.Chunk(2).ToArray();
        if (rows.Any(row => row is not [{ Kind: PvfTokenKind.Int32 }, { Kind: PvfTokenKind.QuotedString }]))
            throw new InvalidDataException("Unexpected quest.lst layout.");

        AddQuest(RoundTableQuestIds.Introduction, "start", RoundTableQuestIds.EntranceMerlin);
        foreach (var quest in RoundTableQuestIds.Summons)
            AddQuest(quest.QuestId, quest.ScriptName, RoundTableQuestIds.Arthur);
        patch.Replace(IndexPath, list, "Register the introduction and eight Round Table summons");

        for (var id = 490003157; id <= 490003164; id++)
        {
            var path = $"stackable/chn_{id}.stk";
            var item = patch.Read(path);
            if (Has(item, "[need material]") || Has(item, "[price]") || !Has(item, "[reset daily purchase item]"))
                throw new InvalidDataException($"Unexpected Round Table reward price or period in {path}.");
            var limit = After(item, "[daily purchase limit]");
            if (!item[limit].IsString || item[limit].Text != "charac" || item[limit + 1] != Sym.Int(1))
                throw new InvalidDataException($"Unexpected Round Table reward limit in {path}.");
            item.AddRange([patch.Tag("[need material]"), Sym.Int(490002898), Sym.Int(1), patch.Tag("[/need material]")]);
            patch.Replace(path, item, "One Camelot seal per daily summons reward");
        }

        const string merlinShop = "itemshop/chn_0927_mage_shop02.shp";
        var shop = patch.Read(merlinShop);
        SetInt(shop, "[NPC]", RoundTableQuestIds.EntranceMerlin, RoundTableQuestIds.ResearchMerlin);
        patch.Replace(merlinShop, shop, "Bind the shop to the research-room Merlin");

        void AddQuest(int id, string name, int npc)
        {
            var relative = Directory + $"chn_table_{name}.qst";
            if (rows.Any(row => row[0].Value == id || row[1].Text.Equals(relative, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Round Table quest index collides at {id}.");
            var path = "n_quest/" + relative;
            var script = patch.Read(path);
            if (script[After(script, "[npc index]")] != Sym.Int(npc)
                || script[After(script, "[grade]")].Text != "[special]"
                || (id != RoundTableQuestIds.Introduction
                    && script[After(script, "[pre required quest]")] != Sym.Int(RoundTableQuestIds.Introduction)))
                throw new InvalidDataException($"Unexpected Round Table quest identity in {path}.");

            // Expose these through the regular quest journal. The server gates offers
            // and acceptance by managed-event state and the existing prerequisite facts.
            var grade = After(script, "[grade]");
            script[grade] = patch.Str(script[grade].Kind, "[side]");
            SetInt(script, "[event]", 1, 0);
            SetInt(script, "[exposed by npc]", 0, 1);
            if (Has(script, "[first exposed by npc]"))
                SetInt(script, "[first exposed by npc]", 0, 1);
            KeepOne(script, "[job]", 1);
            KeepOne(script, "[grow type]", 1);
            KeepOne(script, "[level]", 2);
            patch.Replace(path, script, "Expose the original objective in the ordinary NPC quest journal");
            list.Add(Sym.Int(id));
            list.Add(new(PvfTokenKind.QuotedString, 0, Narrow: System.Text.Encoding.UTF8.GetBytes(relative)));
        }
    }

    private static bool Has(List<Sym> tokens, string tag) => tokens.Any(value => IsTag(value, tag));

    private static int After(List<Sym> tokens, string tag)
    {
        var index = tokens.FindIndex(value => IsTag(value, tag));
        if (index < 0 || index + 1 >= tokens.Count)
            throw new InvalidDataException($"Missing {tag}.");
        return index + 1;
    }

    private static void SetInt(List<Sym> tokens, string tag, int before, int after)
    {
        var index = After(tokens, tag);
        if (tokens[index] != Sym.Int(before))
            throw new InvalidDataException($"Unexpected value for {tag}.");
        tokens[index] = Sym.Int(after);
    }

    private static void KeepOne(List<Sym> tokens, string tag, int count)
    {
        var first = After(tokens, tag);
        for (var index = tokens.Count - 1; index > first; index--)
        {
            if (!IsTag(tokens[index], tag))
                continue;
            if (index + count >= tokens.Count
                || !tokens.Skip(first).Take(count).Zip(tokens.Skip(index + 1).Take(count)).All(row => row.First.SameAs(row.Second)))
                throw new InvalidDataException($"Conflicting declarations for {tag}.");
            tokens.RemoveRange(index, count + 1);
        }
    }

    private static bool IsTag(Sym token, string tag) =>
        token.IsString && token.Text.Equals(tag, StringComparison.OrdinalIgnoreCase);
}
