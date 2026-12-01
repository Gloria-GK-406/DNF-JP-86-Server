using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

internal sealed class StoryBookDomainService(ICharacterRepository characters, ICharacterQuestLogDomainService logs,
    IQuestContentRuleService quests, StoryBookRuleService rules, IOpeningInventoryDomainService inventory,
    ITownAreaDomainService towns, IQuestFactsDomainService facts)
    : IStoryBookDomainService
{
    public async ValueTask<bool> IsChapterAsync(int questId, CancellationToken ct) =>
        (await quests.FindAsync(questId, ct).ConfigureAwait(false))?.IsStoryBookChapter == true;

    public async ValueTask<IReadOnlyList<StoryBookChapter>> ReadAsync(AccountId account, CancellationToken ct)
    {
        var chapterIds = (await quests.AllAsync(ct).ConfigureAwait(false))
            .Where(quest => quest.IsStoryBookChapter).Select(quest => quest.QuestId).ToHashSet();
        if (chapterIds.Count == 0) return [];

        var chapters = new SortedDictionary<int, StoryBookChapter>();
        foreach (var character in await characters.ListByAccountAsync(account, ct).ConfigureAwait(false))
        {
            var log = logs.LogOf(account, character.CharacterId);
            foreach (var carried in await log.CarriedAsync(ct).ConfigureAwait(false))
                if (chapterIds.Contains(carried.QuestId))
                    chapters.TryAdd(carried.QuestId, new(carried.QuestId, false, character.Job, character.Name));
            foreach (var cleared in await log.ClearedAsync(ct).ConfigureAwait(false))
                if (chapterIds.Contains(cleared.QuestId)
                    && (!chapters.TryGetValue(cleared.QuestId, out var old) || !old.Completed))
                    chapters[cleared.QuestId] = new(cleared.QuestId, true, character.Job, character.Name);
        }
        return chapters.Values.ToArray();
    }

    public async ValueTask<OpeningInventoryReceipt> OpenAsync(SelectedSessionIdentity session, BusinessSlot slot,
        int chapter, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (towns.Find(session.CharacterId) is null)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Story books require a town.");

        var source = await inventory.SourceAsync(session, slot, at, ct).ConfigureAwait(false);
        var subject = await facts.SubjectAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        var quest = await rules.ResolveOpeningAsync(source.ItemId, chapter, subject, at, ct).ConfigureAwait(false);

        if ((await ReadAsync(session.AccountId, ct).ConfigureAwait(false)).Any(entry => entry.QuestId == chapter))
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, "This account already opened the chapter.");

        var accepted = await logs.LogOf(session.AccountId, session.CharacterId).AcceptAsync(quest, ct).ConfigureAwait(false);
        if (!accepted.Accepted)
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, $"Cannot open the story book: {accepted.Refusal}.");

        return (await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(slot, source.ItemId, 1)],
            at, footprint, ct).ConfigureAwait(false)).Inventory;
    }
}
