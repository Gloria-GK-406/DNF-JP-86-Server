using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

internal sealed class StoryBookRuleService(IStackableActionDefinitionSource items, IQuestContentRuleService quests,
    IQuestAvailabilityRuleService availability)
{
    public async ValueTask<QuestDefinition> ResolveOpeningAsync(int itemId, int chapter, WorldContentSubject subject,
        DateTimeOffset at, CancellationToken ct)
    {
        var action = await items.GetAsync(itemId, ct).ConfigureAwait(false);
        var quest = await quests.FindAsync(chapter, ct).ConfigureAwait(false);
        if (action is not { IsReadable: true, Action: StackableActionDefinition.StoryBookAction }
            || action.StoryBookChapter != chapter || quest is not { IsStoryBookChapter: true })
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, "The book does not open that chapter.");

        if (subject.Level < action.MinimumLevel || subject.Level > action.MaximumLevel
            || action.ExpiresAtUnixSeconds > 0 && at.ToUnixTimeSeconds() >= action.ExpiresAtUnixSeconds
            || !await availability.MeetsRequirementsAsync(quest, subject, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Story book requirements are unmet.");

        return quest;
    }
}
