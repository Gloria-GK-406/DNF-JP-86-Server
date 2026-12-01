using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Quests;

public sealed record QuestItemRequirementState(int ItemId, int Required, long Held)
{
    public long Missing => Math.Max(0, Required - Held);
}
public sealed record AcceptedQuestState(CarriedQuest Quest, IReadOnlyList<QuestItemRequirementState> Items)
{
    public bool? CompletionAllowed { get; init; }
    public bool CanComplete => CompletionAllowed ?? new QuestTrigger(unchecked((uint)Quest.TriggerValue)).IsComplete;
}
/// <summary>Quantities are authoritative; shared materials absent from this map are zero.</summary>
public sealed record QuestHoldingsFacts(IReadOnlyDictionary<int, long> Quantities);

/// <summary>Pure effective-state calculation, also used against settlement preview facts.</summary>
public interface IQuestStateRuleService
{
    QuestHoldingsFacts Holdings(IEnumerable<ItemSnapshot> main, IEnumerable<ItemSnapshot> shared, int gold);
    (IReadOnlyList<QuestItemRequirementState> Items, long MissingCount) EvaluateItemRequirements(
        IReadOnlyList<SeekingItemRequirement> requirements, QuestHoldingsFacts holdings);
    ValueTask<IReadOnlyList<AcceptedQuestState>> EvaluateAsync(IReadOnlyList<CarriedQuest> carried,
        IReadOnlyList<ClearedQuest> cleared, QuestHoldingsFacts holdings, CancellationToken ct);
}
/// <summary>Read-only external facts; never mutates containers or quest progress.</summary>
public interface IQuestFactsDomainService
{
    ValueTask<QuestHoldingsFacts> HoldingsAsync(CharacterId character, CancellationToken ct);
    /// <summary>Durable holdings for queued consumers, independent of online container bindings.</summary>
    ValueTask<QuestHoldingsFacts> PersistentHoldingsAsync(AccountId account, CharacterId character, CancellationToken ct);
    ValueTask<WorldContentSubject> SubjectAsync(AccountId account, CharacterId character, CancellationToken ct);
}
/// <summary>Quest-owned eligibility rules; World is only a projection consumer.</summary>
public interface IQuestAvailabilityRuleService
{
    ValueTask<bool> MeetsRequirementsAsync(QuestDefinition quest, WorldContentSubject subject, CancellationToken ct);
    ValueTask<bool> IsExpertJobQuestAsync(QuestDefinition quest, CancellationToken ct);
    /// <summary>Incompatible quests to remove, or null when an accepted quest blocks the change.</summary>
    ValueTask<IReadOnlySet<int>?> PlanCareerChangeAsync(IReadOnlySet<int> carriedQuestIds,
        IReadOnlyList<int> trackedQuestIds, CharacterCareer before, CharacterCareer after, CancellationToken ct);
}
/// <summary>Read quest state and resolve the current offer list, initializing daily offers when needed.</summary>
public interface IQuestQueryDomainService
{
    ValueTask<IReadOnlyList<AcceptedQuestState>> ReadAcceptedAsync(AccountId account, CharacterId character, CancellationToken ct);
    ValueTask<AvailableQuestEntryState> ReadAvailableAsync(AccountId account, CharacterId character, CancellationToken ct);

    /// <summary>A cycle run, cleared, for a quest the client can name.</summary>
    bool IsCycleClear(Dfo.Server.Abstractions.World.DungeonRunState? run);

    /// <summary>A cycle clear whose quest is among <paramref name="accepted"/> and can be completed from inside the run.</summary>
    bool CanSubmitCycleQuest(Dfo.Server.Abstractions.World.DungeonRunState? run, IReadOnlyList<AcceptedQuestState> accepted);
}
