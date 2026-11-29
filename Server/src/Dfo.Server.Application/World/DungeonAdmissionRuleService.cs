using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Quests;

namespace Dfo.Server.Application.World;

internal sealed class DungeonAdmissionRuleService(IDungeonAdmissionDefinitionSource source, IQuestContentRuleService quests)
    : IDungeonAdmissionRuleService
{
    public ValueTask<DungeonAdmissionDefinition?> GetAsync(int dungeonId, CancellationToken ct) => source.GetAdmissionAsync(dungeonId, ct);

    public async ValueTask<IReadOnlySet<int>> OrdinaryOpeningQuestsAsync(DungeonAdmissionDefinition definition, CancellationToken ct)
    {
        // DriftCave's ordinary list checks the epic associations on dungeons with both ordinary and story mazes.
        var openingQuests = new HashSet<int>();
        foreach (var questId in definition.StoryMazeQuestIds)
        {
            if (await quests.FindAsync(questId, ct).ConfigureAwait(false) is { Grade: QuestGrade.Epic })
                openingQuests.Add(questId);
        }
        return openingQuests;
    }
}
