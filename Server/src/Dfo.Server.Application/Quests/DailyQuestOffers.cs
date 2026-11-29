using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Quests;

/// <summary>The selected daily tasks for each character that has refreshed in this process's current business day.</summary>
internal sealed class DailyQuestOffers(IDailyResetRuleService reset, TimeProvider clock, IDomainTransactionAccessor transactions)
{
    private readonly object gate = new();
    private readonly Dictionary<CharacterId, Dictionary<OfferSlot, int>> offers = [];
    private DateOnly? day;

    // The fixed dailies here belong to the ancient quest cycle. Daily content with other
    // lifecycle rules, such as Giant Dragon exchanges, keeps its existing policy.
    public static bool Manages(QuestDefinition quest) =>
        quest is { Grade: QuestGrade.Daily, QuestId: 1994 or 4533 }
            or { Grade: QuestGrade.DailyRandom, DailyRandomGroupId: not null };

    public HashSet<int> Select(CharacterId character, IReadOnlyList<QuestDefinition> carried,
        IReadOnlyList<QuestDefinition> eligible)
    {
        GameplayWriteAssertion.Writing(nameof(DailyQuestOffers) + "." + nameof(Select));
        lock (gate)
        {
            // The first access past the reset invalidates the entire process-local set.
            var currentDay = reset.PeriodDay(clock.GetUtcNow());
            if (day != currentDay)
            {
                day = currentDay;
                offers.Clear();
            }

            if (!offers.TryGetValue(character, out var selected))
            {
                selected = [];
                foreach (var quest in carried)
                    selected.TryAdd(OfferSlot.For(quest), quest.QuestId);
                foreach (var candidates in eligible.GroupBy(OfferSlot.For))
                {
                    if (selected.ContainsKey(candidates.Key))
                        continue;
                    var variants = candidates.ToArray();
                    selected.Add(candidates.Key, variants[Random.Shared.Next(variants.Length)].QuestId);
                }
                offers.Add(character, selected);
            }

            return selected.Values.ToHashSet();
        }
    }

    public void RemoveOnCommit(CharacterId character, QuestDefinition quest)
    {
        GameplayWriteAssertion.Writing(nameof(DailyQuestOffers) + "." + nameof(RemoveOnCommit));
        var slot = OfferSlot.For(quest);
        lock (gate)
        {
            if (!offers.TryGetValue(character, out var selected) || !selected.ContainsKey(slot))
                return;

            var transaction = transactions.Current
                ?? throw new InvalidOperationException("Daily quest delivery requires a transaction.");
            transaction.RegisterAfterCommit((this, character, slot), _ =>
            {
                // This callback belongs to the selection validated by this delivery. A
                // selection built for a later business day is independent.
                lock (gate)
                    selected.Remove(slot);
                return ValueTask.CompletedTask;
            });
        }
    }

    private readonly record struct OfferSlot(bool IsGroup, int Id)
    {
        public static OfferSlot For(QuestDefinition quest) =>
            quest.DailyRandomGroupId is { } group ? new(true, group) : new(false, quest.QuestId);
    }
}
