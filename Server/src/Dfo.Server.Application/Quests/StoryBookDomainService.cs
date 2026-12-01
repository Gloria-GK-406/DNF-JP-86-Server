using System.Runtime.CompilerServices;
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
    // Both handlers receive the canonical selected-session instance from the online registry.
    // Unconfirmed openings end with that selection and do not reserve or remove an item.
    private readonly ConditionalWeakTable<SelectedSessionIdentity, StoryBookOpening> pending = new();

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

    public async ValueTask<StoryBookOpening> PrepareAsync(SelectedSessionIdentity session, BusinessSlot slot,
        int chapter, DateTimeOffset at, CancellationToken ct)
    {
        var (source, _) = await ResolveAsync(session, slot, chapter, at, ct).ConfigureAwait(false);
        if (await AlreadyOpenedAsync(session.AccountId, chapter, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, "This account already opened the chapter.");
        return new(chapter, slot, source.ItemUid);
    }

    public void Arm(SelectedSessionIdentity session, StoryBookOpening opening) => pending.AddOrUpdate(session, opening);
    public void Disarm(SelectedSessionIdentity session) => pending.Remove(session);

    public async ValueTask<StoryBookAcceptance> AcceptAsync(SelectedSessionIdentity session, ushort chapter,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (await AlreadyOpenedAsync(session.AccountId, chapter, ct).ConfigureAwait(false))
            return StoryBookAcceptance.Refuse(QuestAcceptanceRefusal.AlreadyCarried);
        if (!pending.TryGetValue(session, out var opening) || opening.Chapter != chapter)
            return StoryBookAcceptance.Refuse(QuestAcceptanceRefusal.NotAcceptable);
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        var (source, quest) = await ResolveAsync(session, opening.Slot, chapter, at, ct).ConfigureAwait(false);
        if (source.ItemUid != opening.ItemUid)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "The prepared story book has moved.");

        var accepted = await logs.LogOf(session.AccountId, session.CharacterId).AcceptAsync(quest, ct).ConfigureAwait(false);
        if (!accepted.Accepted)
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, $"Cannot open the story book: {accepted.Refusal}.");

        var receipt = (await inventory.ApplyAsync(session, [new ConsumeFromContainerEffect(opening.Slot, source.ItemId, 1)],
            at, footprint, ct).ConfigureAwait(false)).Inventory;
        return new(receipt, unchecked((uint)accepted.TriggerValue));
    }

    private async ValueTask<(ItemReference Item, QuestDefinition Quest)> ResolveAsync(SelectedSessionIdentity session,
        BusinessSlot slot, int chapter, DateTimeOffset at, CancellationToken ct)
    {
        if (towns.Find(session.CharacterId) is null)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Story books require a town.");

        var source = await inventory.SourceAsync(session, slot, at, ct).ConfigureAwait(false);
        var subject = await facts.SubjectAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        var quest = await rules.ResolveOpeningAsync(source.ItemId, chapter, subject, at, ct).ConfigureAwait(false);
        return (source, quest);
    }

    private async ValueTask<bool> AlreadyOpenedAsync(AccountId account, int chapter, CancellationToken ct) =>
        (await ReadAsync(account, ct).ConfigureAwait(false)).Any(entry => entry.QuestId == chapter);
}
