using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Quests;

internal sealed class DailyChallengeDomainService(IDailyChallengeStore store,
    DailyChallengeRuleService rules, IDailyResetRuleService days, TimeProvider clock,
    ICharacterDailyChallengeTable groups, ICharacterDailyChallengeEntryTable entries, ICharacterQuestLogDomainService quests,
    ICharacterDomainService characters, IDailyActivityDefinitionSource definitions, IItemDeliveryDomainService delivery,
    ICharacterTable owners, IQuestContentRuleService content, IQuestFactsDomainService questFacts, IEventService events)
    : IDailyChallengeDomainService
{
    public async ValueTask<bool> IsCurrentAsync(CharacterId character, long period, CancellationToken ct) =>
        period == days.PeriodStart(clock.GetUtcNow()).UtcTicks
        && await store.FindPeriodAsync(character, ct).ConfigureAwait(false) == period;

    public async ValueTask<bool> PrepareAsync(CharacterId character, byte level, DateTimeOffset at, CancellationToken ct)
    {
        var period = days.PeriodStart(at).UtcTicks;
        if (await store.FindPeriodAsync(character, ct).ConfigureAwait(false) is { } existing && existing >= period)
            return false;

        var groups = await rules.BuildAsync(character, level, days.PeriodDay(at), ct).ConfigureAwait(false);
        await store.ReplaceAsync(character, period, groups, ct).ConfigureAwait(false);
        await RefreshCollectionAsync(character, period, null, ct).ConfigureAwait(false);
        return true;
    }

    internal async ValueTask<bool> RefreshCollectionAsync(CharacterId character, long period,
        IReadOnlySet<int>? changedItems, CancellationToken ct)
    {
        var collection = await entries.ReadAsync(character, 4, ct).ConfigureAwait(false);
        if (collection.Count == 0 || await owners.FindOwnerAsync(character, ct).ConfigureAwait(false) is not { } account)
            return false;
        QuestHoldingsFacts? holdings = null;
        var cleared = (await quests.LogOf(account, character).ClearedAsync(ct).ConfigureAwait(false))
            .Where(x => x.Mark != 0).Select(x => x.QuestId).ToHashSet();
        var changed = false;
        foreach (var entry in collection)
        {
            var quest = await content.FindAsync(entry.TrackLikeId, ct).ConfigureAwait(false);
            if (quest is not { ObjectiveTypeCode: "seeking", SeekingItems: { Count: > 0 } requirements }
                || changedItems is not null && !requirements.Any(x => changedItems.Contains(x.ItemId))) continue;
            holdings ??= await questFacts.PersistentHoldingsAsync(account, character, ct).ConfigureAwait(false);
            var remaining = cleared.Contains(quest.QuestId) ? 0 : checked((int)requirements
                .Sum(x => new QuestItemRequirementState(x.ItemId, x.RequiredCount, holdings.Quantities.GetValueOrDefault(x.ItemId)).Missing));
            changed |= await store.SetRemainingAsync(character, period, quest.QuestId, remaining, ct).ConfigureAwait(false);
        }
        return changed;
    }

    public async ValueTask<bool> CanClaimEntryAsync(CharacterId character, int quest, bool checksHoldings,
        DateTimeOffset at, CancellationToken ct)
        => await FindEntryAsync(character, quest, at, ct).ConfigureAwait(false) is { } entry
            && (entry.ValueB == 0 || checksHoldings);

    public async ValueTask<int?> RemainingAsync(CharacterId character, int quest, CancellationToken ct)
        => (await FindEntryAsync(character, quest, clock.GetUtcNow(), ct).ConfigureAwait(false))?.ValueB;

    public async ValueTask<bool> AdvanceReportedClearAsync(AccountId account, CharacterId character, int quest,
        DungeonRunState run, CancellationToken ct)
    {
        if (run is not { IsSettled: true, ClearOpen: true, Layout.IsPractice: false, ClearedAt: { } clearedAt }
            || run.RunId.Value == Guid.Empty
            || !run.ClearParticipants.Any(member => member.AccountId == account && member.CharacterId == character))
            return false;

        var period = days.PeriodStart(clearedAt).UtcTicks;
        if (period != days.PeriodStart(clock.GetUtcNow()).UtcTicks
            || !await store.AdvanceAsync(character, period, run.RunId.Value, quest, ct).ConfigureAwait(false))
            return false;

        await events.EnqueueAsync(new DailyChallengeChanged(character, period, run.RunId.Value), ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<DailyChallengeEntryRow?> FindEntryAsync(CharacterId character, int quest,
        DateTimeOffset at, CancellationToken ct)
    {
        if (await store.FindPeriodAsync(character, ct).ConfigureAwait(false) != days.PeriodStart(at).UtcTicks) return null;
        foreach (var group in await groups.ReadAsync(character, ct).ConfigureAwait(false))
        {
            if (group.GroupIndex is < 0 or > 4) continue;
            var assigned = await entries.ReadAsync(character, group.GroupIndex, ct).ConfigureAwait(false);
            if (assigned.SingleOrDefault(x => x.TrackLikeId == quest) is { } entry) return entry;
        }
        return null;
    }

    public async ValueTask<ItemDeliveryReceipt?> ClaimGroupAsync(AccountId account, CharacterId character, uint index,
        DateTimeOffset at, CancellationToken ct)
    {
        if (index > 4 || await store.FindPeriodAsync(character, ct).ConfigureAwait(false) != days.PeriodStart(at).UtcTicks)
            return null;
        var group = (await groups.ReadAsync(character, ct).ConfigureAwait(false)).SingleOrDefault(x => x.GroupIndex == index);
        if (group is null || group.Claimed
            || await definitions.GetAsync(group.GroupId, ct).ConfigureAwait(false) is not { } definition
            || await characters.Get(character).ProgressAsync(ct).ConfigureAwait(false) is not { } progress)
            return null;
        var assigned = await entries.ReadAsync(character, group.GroupIndex, ct).ConfigureAwait(false);
        var cleared = (await quests.LogOf(account, character).ClearedAsync(ct).ConfigureAwait(false))
            .Where(x => x.Mark != 0).Select(x => x.QuestId).ToHashSet();
        // A21's client defaults an omitted threshold to two.
        if (assigned.Count(x => cleared.Contains(x.TrackLikeId)) < (definition.RequiredCompletionCount ?? 2)) return null;
        var grants = definition.Rewards.Where(x => x.Level.Includes(progress.Level))
            .Select(x => new ItemDeliveryGrant(x.ItemTemplateId, x.Count)).ToArray();
        if (grants.Length == 0 || !await store.MarkGroupClaimedAsync(character, (int)index, at, ct).ConfigureAwait(false))
            return null;
        return await delivery.DeliverAsync(account, character, grants, "daily-challenge", ct,
            ItemDeliveryMode.InventoryOnly).ConfigureAwait(false);
    }
}
