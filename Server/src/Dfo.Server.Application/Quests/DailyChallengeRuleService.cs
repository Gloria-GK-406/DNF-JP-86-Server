using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Quests;

internal sealed class DailyChallengeRuleService(IDailyActivityDefinitionSource activities, IQuestContentRuleService quests,
    IDungeonDefinitionSource dungeons, ISkillRuleDefinitionSource skillDefinitions)
{
    public async ValueTask<IReadOnlyList<DailyChallengeSeedGroup>> BuildAsync(
        CharacterId character, byte level, CharacterCareer? career, DateOnly day, CancellationToken ct)
    {
        var groups = await activities.GetAllAsync(ct).ConfigureAwait(false);
        var selected = new HashSet<int>();
        var generated = new List<DailyChallengeSeedGroup>();
        bool? canOfferAwakening = null;
        for (var index = 0; index < Math.Min(5, groups.Count); index++)
        {
            var group = groups[index];
            if (!group.Level.Includes(level)) continue;
            var entries = new List<DailyChallengeSeedEntry>();
            foreach (var slot in group.Slots.Take(group.SlotCountForLevel(level)))
            {
                var candidates = new List<DailyChallengeSeedEntry>();
                foreach (var id in slot.QuestIds.Distinct())
                {
                    if (selected.Contains(id)) continue;
                    var quest = await quests.FindAsync(id, ct).ConfigureAwait(false);
                    if (quest?.Grade != QuestGrade.Challenge || quest.RequiredLevel is not { } band || !band.Includes(level))
                        continue;
                    if (MatchesFirstAwakening(quest))
                    {
                        canOfferAwakening ??= career is { } value && CanOfferFirstAwakening(value);
                        if (!canOfferAwakening.Value) continue;
                    }
                    var target = TargetFor(quest);
                    if (target > 0) candidates.Add(new(id, target));
                }
                if (candidates.Count == 0) continue;
                var seed = StableSlotSeed(character.Value, day.DayNumber, group.GroupId, slot.SlotIndex);
                var entry = candidates[(int)(seed % (uint)candidates.Count)];
                selected.Add(entry.QuestId);
                entries.Add(entry);
            }
            if (entries.Count > 0) generated.Add(new(index, group.GroupId, entries));
        }
        return generated;
    }

    internal async ValueTask<ItemDeliveryGrant[]> GroupRewardAsync(int groupId, int claimedEntries, byte level, CancellationToken ct)
    {
        var definition = await activities.GetAsync(groupId, ct).ConfigureAwait(false);
        // A21's client defaults an omitted threshold to two.
        if (definition is null || claimedEntries < (definition.RequiredCompletionCount ?? 2)) return [];
        return definition.Rewards.Where(reward => reward.Level.Includes(level))
            .Select(reward => new ItemDeliveryGrant(reward.ItemTemplateId, reward.Count)).ToArray();
    }

    internal bool CanOfferFirstAwakening(CharacterCareer career) => FirstAwakenings(career).Any();

    internal bool MatchesFirstAwakeningCost(CharacterCareer career, int skillId, int cubes) =>
        FirstAwakenings(career).Any(skill => skill.SkillId == skillId && skill.FixedColorlessCubeCost == cubes);

    private IEnumerable<SkillRuleDefinition> FirstAwakenings(CharacterCareer career)
    {
        var catalog = skillDefinitions.Get(career.Job);
        foreach (var grant in catalog.FreeGrants)
            if (grant.IsAwakeningSkill && grant.Awakening == 1 && grant.GrowType == career.GrowType
                && catalog.Skills.GetValueOrDefault(grant.SkillId) is { IsActive: true, FixedColorlessCubeCost: > 0 } skill)
                yield return skill;
    }

    internal static int TargetFor(QuestDefinition quest) => quest.ObjectiveTypeCode switch
    {
        "clear a dungeon" when quest.ObjectiveSubType == 6 => quest.DungeonClearSubArguments.FirstOrDefault(1),
        "clear a dungeon" when quest.ObjectiveSubType is 5 or 7 => 1,
        "condition under clear" when IsClientReportedClear(quest) => 1,
        "condition under clear" when quest.ObjectiveSubType == 6 && quest.ObjectiveArguments.Count >= 2 =>
            quest.ObjectiveArguments.Count == 2 ? 1 : quest.ObjectiveArguments[^1],
        "condition under clear" when quest.ObjectiveSubType is 0 or 4 or 5 or 7 or 11 or 23 && quest.ObjectiveArguments.Count >= 3 =>
            quest.ObjectiveArguments[^1],
        "clear quest by grade" when quest.ObjectiveArguments.Count == 2 => quest.ObjectiveArguments[1],
        "hunt monster" when quest.ObjectiveArguments.Count == 4 || IsOtherverseHunt(quest) => quest.ObjectiveArguments[^1],
        "use skill" when MatchesColorlessSkill(quest) || MatchesFirstAwakening(quest) => quest.ObjectiveArguments[1],
        "disjoint item" when MatchesDisjoint(quest) => quest.ObjectiveCheckCount ?? 0,
        "seeking" when quest.SeekingItems is { Count: > 0 } items => items.Sum(x => x.RequiredCount),
        _ => 0,
    };

    internal async ValueTask<bool> MatchesClearAsync(QuestDefinition quest, DungeonClearSettled clear, byte level,
        CancellationToken ct)
    {
        var args = quest.ObjectiveArguments;
        if (quest.ObjectiveTypeCode == "clear a dungeon")
        {
            var declared = false;
            for (var i = 0; i + 1 < args.Count; i += 2)
                declared |= args[i] == clear.DungeonId && (int)clear.Difficulty >= args[i + 1];
            if (!declared) return false;
            return quest.ObjectiveSubType switch
            {
                5 when quest.DungeonClearSubArguments.Count == 2 => clear.PartySize >= quest.DungeonClearSubArguments[0],
                6 => true,
                7 when quest.DungeonClearSubArguments.Count == 1 => clear.ClientRankPoint >= quest.DungeonClearSubArguments[0],
                _ => false,
            };
        }
        if (quest.ObjectiveTypeCode != "condition under clear" || args.Count < 2 || (int)clear.Difficulty < args[1]
            || !await MatchesDungeonAsync(args[0], clear.DungeonId, level, ct).ConfigureAwait(false))
            return false;
        return quest.ObjectiveSubType switch
        {
            0 when args.Count == 4 => clear.ElapsedSeconds <= args[2],
            4 => !clear.UsedReviveCoin,
            5 when args.Count == 4 => clear.PartySize >= args[2],
            6 => true,
            7 when args.Count == 4 => clear.ClientRankPoint >= args[2],
            11 => clear.AllRoomsCleared,
            23 => clear.HellPartyDefeated,
            _ => false,
        };
    }

    internal async ValueTask<bool> MatchesKillAsync(QuestDefinition quest, MonsterDefeated kill, byte level, CancellationToken ct)
    {
        if (quest.ObjectiveTypeCode != "hunt monster") return false;
        var args = quest.ObjectiveArguments;
        if (IsOtherverseHunt(quest))
        {
            // The four other quests in the same group use exactly these two Otherverse dungeon families.
            return kill.DungeonId is >= 62 and <= 67 or >= 180 and <= 185;
        }
        if (args.Count != 4 || kill.Difficulty < args[1]
            || !await MatchesDungeonAsync(args[0], kill.DungeonId, level, ct).ConfigureAwait(false)) return false;
        return args[2] switch
        {
            -3 => kill.Rank == (int)MonsterRank.Boss,
            -4 => kill.Rank is (int)MonsterRank.Champion or (int)MonsterRank.SuperChampion,
            >= 0 => kill.MonsterId == args[2],
            _ => false,
        };
    }

    internal static bool MatchesDisjoint(QuestDefinition quest) =>
        quest.ObjectiveTypeCode == "disjoint item" && quest.ObjectiveSubType == 0
        && quest.ObjectiveArguments is [-2, -1, -1];

    internal static bool MatchesColorlessSkill(QuestDefinition quest) =>
        quest.ObjectiveTypeCode == "use skill" && quest.ObjectiveArguments is [0, > 0];

    internal static bool MatchesFirstAwakening(QuestDefinition quest) =>
        quest.ObjectiveTypeCode == "use skill" && quest.ObjectiveArguments is [1, > 0];

    internal static bool IsClientReportedClear(QuestDefinition quest) =>
        quest.ObjectiveTypeCode == "condition under clear" && quest.ObjectiveSubType is 1 or 10
        && quest.ObjectiveArguments.Count == 3;

    private static bool IsOtherverseHunt(QuestDefinition quest) =>
        quest.QuestId == 14743 && quest.ObjectiveArguments is [-2, 13, -1, -11, 15];

    private async ValueTask<bool> MatchesDungeonAsync(int selector, int dungeon, byte level, CancellationToken ct)
    {
        if (selector >= 0) return selector == dungeon;
        if (selector == -1) return true;
        return selector == -3 && await dungeons.GetAsync(dungeon, ct).ConfigureAwait(false) is { } definition
            && DungeonRecommendation.IsRecommended(definition, level);
    }

    internal static bool MatchesCompletedQuest(QuestDefinition challenge, QuestDefinition completed) =>
        challenge.ObjectiveTypeCode == "clear quest by grade" && challenge.ObjectiveArguments.Count == 2
        && completed.Grade is not (null or QuestGrade.Challenge)
        && (challenge.ObjectiveArguments[0] == -1 || challenge.ObjectiveArguments[0] == 0 && completed.Grade == QuestGrade.Epic);

    private static uint StableSlotSeed(long character, int day, int group, int slot)
    {
        unchecked
        {
            // The result is stable across restarts and does not depend on the runtime's hash seed.
            var seed = ((uint)character ^ (uint)(character >> 32)) * 0x9E3779B1u + (uint)day;
            seed = (seed ^ (uint)group) * 0x85EBCA77u;
            seed = (seed ^ (uint)slot) * 0xC2B2AE3Du;
            return seed ^ (seed >> 16);
        }
    }
}
