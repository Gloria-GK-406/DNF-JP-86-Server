using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using static Dfo.Server.Application.Quests.QuestAvailabilityRuleService;

namespace Dfo.Server.Application.Quests;

/// <summary>Resolves offers and owns each character's selected daily tasks for the current business day.</summary>
internal sealed class QuestOfferDomainService(QuestAvailabilityRuleService availability,
    IDailyResetRuleService reset, TimeProvider clock, IDomainTransactionAccessor transactions)
{
    private readonly object gate = new();
    private readonly Dictionary<CharacterId, Dictionary<DailyOfferSlot, int>> offers = [];
    private DateOnly? day;

    public async ValueTask<AvailableQuestEntryState> ReadAvailableAsync(WorldContentSubject subject, CancellationToken ct)
    {
        var candidates = await availability.EvaluateOffersAsync(subject, subject.CharacterId.HasValue, ct).ConfigureAwait(false);
        if (subject.CharacterId is not { } character || !candidates.HasManagedDailies)
            return new(candidates.Ordinary);

        GameplayWriteAssertion.Writing(nameof(QuestOfferDomainService) + "." + nameof(ReadAvailableAsync));
        var selected = GetOrSelectDailyOffers(character, candidates);
        return ProjectSelectedOffers(candidates, selected);
    }

    private HashSet<int> GetOrSelectDailyOffers(CharacterId character, QuestOfferCandidates candidates)
    {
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
                selected = SelectDailyOffers(candidates, Random.Shared.Next());
                offers.Add(character, selected);
            }

            return selected.Values.ToHashSet();
        }
    }

    public void RemoveOnCommit(CharacterId character, QuestDefinition quest)
    {
        GameplayWriteAssertion.Writing(nameof(QuestOfferDomainService) + "." + nameof(RemoveOnCommit));
        var slot = DailyOfferSlot.For(quest);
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
}
