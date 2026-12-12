using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Quests;

internal sealed class DailyChallengeProgressSubscriber(
    IDailyChallengeStore store, ICharacterDailyChallengeTable groups, ICharacterDailyChallengeEntryTable entries,
    IQuestContentRuleService content, ICharacterDomainService characters,
    DailyChallengeRuleService rules, IDailyResetRuleService days, TimeProvider clock, IEventService events,
    DailyChallengeDomainService challenges, ICharacterTable owners)
    : IDomainEventSubscriber<DungeonClearSettled>, IDomainEventSubscriber<QuestCompleted>,
      IDomainEventSubscriber<MonsterDefeated>, IDomainEventSubscriber<EquipmentDisjointedAtMachine>,
      IDomainEventSubscriber<InventoryContentsChanged>, IDomainEventSubscriber<ColorlessSkillCostPaid>, IDomainEventSubscriber<FirstAwakeningUsed>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DungeonClearSettled> message, CancellationToken ct)
    {
        // Any kind of run counts, paid or not, once its clear is open; the quest rules narrow it from there.
        var clear = message.Payload;
        if (clear is not { ClearOpen: true, IsPractice: false, ClearedAt: { } clearedAt }) return;
        var progress = await characters.Get(clear.Character).ProgressAsync(ct).ConfigureAwait(false);
        if (progress is null) return;
        await AdvanceAsync(clear.Character, clearedAt, clear.RunId.Value, clear.RunId.Value,
            (quest, token) => rules.MatchesClearAsync(quest, clear, progress.Level, token), ct).ConfigureAwait(false);
    }

    public async ValueTask HandleAsync(DomainEventEnvelope<MonsterDefeated> message, CancellationToken ct)
    {
        var kill = message.Payload;
        var progress = await characters.Get(kill.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        if (progress is null) return;
        await AdvanceAsync(kill.CharacterId, message.OccurredAt, message.EventId, null,
            (quest, token) => rules.MatchesKillAsync(quest, kill, progress.Level, token), ct).ConfigureAwait(false);
    }

    public ValueTask HandleAsync(DomainEventEnvelope<EquipmentDisjointedAtMachine> message, CancellationToken ct) =>
        AdvanceAsync(message.Payload.Character, message.OccurredAt, message.EventId, null,
            (quest, _) => ValueTask.FromResult(DailyChallengeRuleService.MatchesDisjoint(quest)), ct);

    public ValueTask HandleAsync(DomainEventEnvelope<ColorlessSkillCostPaid> message, CancellationToken ct) =>
        AdvanceAsync(message.Payload.Character, message.OccurredAt, message.EventId, null,
            (quest, _) => ValueTask.FromResult(DailyChallengeRuleService.MatchesColorlessSkill(quest)), ct);

    public ValueTask HandleAsync(DomainEventEnvelope<FirstAwakeningUsed> message, CancellationToken ct) =>
        AdvanceAsync(message.Payload.Character, message.OccurredAt, message.EventId, null,
            (quest, _) => ValueTask.FromResult(DailyChallengeRuleService.MatchesFirstAwakening(quest)), ct);

    public async ValueTask HandleAsync(DomainEventEnvelope<InventoryContentsChanged> message, CancellationToken ct)
    {
        var period = days.PeriodStart(clock.GetUtcNow()).UtcTicks;
        var change = message.Payload;
        var items = change.ChangedItemIds.IsDefaultOrEmpty ? null : change.ChangedItemIds.ToHashSet();
        async ValueTask RefreshAsync(CharacterId character)
        {
            if (await challenges.IsCurrentAsync(character, period, ct).ConfigureAwait(false)
                && await challenges.RefreshCollectionAsync(character, period, items, ct).ConfigureAwait(false))
                await events.EnqueueAsync(new DailyChallengeChanged(character, period, null), ct).ConfigureAwait(false);
        }
        if (change.Container.TryGetCharacterOwner(out var id, out var type) && type == InventoryContainerType.Main)
            await RefreshAsync(id).ConfigureAwait(false);
        else if (change.Container.TryGetAccountOwner(out var account, out type) && type == InventoryContainerType.SharedMaterial)
        {
            foreach (var row in await owners.ReadByAccountAsync(account, ct).ConfigureAwait(false))
                await RefreshAsync(new(row.CharacterId)).ConfigureAwait(false);
        }
    }

    public async ValueTask HandleAsync(DomainEventEnvelope<QuestCompleted> message, CancellationToken ct)
    {
        var completed = await content.FindAsync(message.Payload.QuestId, ct).ConfigureAwait(false);
        if (completed is null || completed.Grade == QuestGrade.Challenge) return;
        await AdvanceAsync(message.Payload.CharacterId, message.OccurredAt, message.EventId, null,
            (quest, _) => ValueTask.FromResult(DailyChallengeRuleService.MatchesCompletedQuest(quest, completed)),
            ct).ConfigureAwait(false);
    }

    private async ValueTask AdvanceAsync(CharacterId character, DateTimeOffset occurredAt, Guid source, Guid? run,
        Func<QuestDefinition, CancellationToken, ValueTask<bool>> matches, CancellationToken ct)
    {
        var period = days.PeriodStart(occurredAt).UtcTicks;
        if (period != days.PeriodStart(clock.GetUtcNow()).UtcTicks) return;
        var reset = false;
        if (await store.FindPeriodAsync(character, ct).ConfigureAwait(false) != period)
        {
            var progress = await characters.Get(character).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null || !await challenges.PrepareAsync(character, progress.Level, occurredAt, ct).ConfigureAwait(false))
                return;
            reset = true;
        }
        var changed = false;
        foreach (var group in await groups.ReadAsync(character, ct).ConfigureAwait(false))
        {
            if (group.GroupIndex is < 0 or > 4) continue;
            foreach (var entry in await entries.ReadAsync(character, group.GroupIndex, ct).ConfigureAwait(false))
            {
                if (entry.ValueB <= 0 || await content.FindAsync(entry.TrackLikeId, ct).ConfigureAwait(false) is not { Grade: QuestGrade.Challenge } quest
                    || !await matches(quest, ct).ConfigureAwait(false)) continue;
                changed |= await store.AdvanceAsync(character, period, source, entry.TrackLikeId, ct).ConfigureAwait(false);
            }
        }
        if (changed || reset)
            await events.EnqueueAsync(new DailyChallengeChanged(character, period, changed ? run : null)
                { QuestVisibilityChanged = reset }, ct).ConfigureAwait(false);
    }
}

internal sealed class DailyChallengeNotificationSubscriber(IEventService events) : IDomainEventSubscriber<DailyChallengeChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DailyChallengeChanged> message, CancellationToken ct)
    {
        var changed = message.Payload;
        await events.ProjectAsync(new NotificationAudience.TheseCharacters([changed.Character]),
            new DailyChallengeViewChanged(changed.Character, changed.Period, changed.DungeonClear)
                { QuestVisibilityChanged = changed.QuestVisibilityChanged }, ct).ConfigureAwait(false);
    }
}
