using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

/// <summary>
/// The Growth Support rescue quest: offered once a day while the event is open, taken from the guide, completed by
/// destroying the capsule the event places in a solo run started after taking it, and handed in once a day.
/// </summary>
internal sealed class GrowthSupportRescueQuest(
    GrowthSupportRescueRuleService rules,
    IEventManagementDomainService events,
    ITownAreaDomainService town,
    ICharacterDailyCounterTable counters,
    IDungeonRunCombatDomainService combat,
    TimeProvider clock) : IQuestRuleParticipant
{
    private const string CounterKey = "growth-support.rescue-quest";

    public int QuestId => GrowthSupportRescueRuleService.QuestId;

    public ValueTask<bool> MayAcceptAsync(CharacterId character, CancellationToken ct) =>
        ValueTask.FromResult(GrowthSupportRescueRuleService.IsAcceptanceArea(town.Find(character)?.Area));

    public async ValueTask<bool> IsOfferedAsync(CharacterId character, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        return await IsOpenAsync(at, ct).ConfigureAwait(false)
            && await counters.FindClaimedPeriodAsync(character, CounterKey, ct).ConfigureAwait(false) != rules.Period(at);
    }

    public async ValueTask<bool> TryHandInAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!await IsOpenAsync(at, ct).ConfigureAwait(false)) return false;
        var period = rules.Period(at);
        if (await counters.FindClaimedPeriodAsync(character, CounterKey, ct).ConfigureAwait(false) == period) return false;
        return await counters.ClaimAsync(character, CounterKey, period, ct).ConfigureAwait(false) == 1;
    }

    /// <summary>
    /// The client reports the rescue natively when it destroys the capsule itself; the report is honoured only while
    /// the capsule still stands in the character's solo run, and claims it so the destruction is not counted twice.
    /// </summary>
    public async ValueTask<QuestAdvance?> ApplyClientReportAsync(AccountId account, IQuestLog log, byte selector,
        bool increment, bool isFresh, CancellationToken ct)
    {
        if (!GrowthSupportRescueRuleService.MatchesNativeReport(QuestId, selector, isFresh, increment)) return null;
        var character = log.CharacterId;
        var run = combat.Find(character);
        if (run is null || GrowthSupportRescueRuleService.ReportTarget(run, account, character) is not { } objectCode)
            return null;

        var carried = await PendingInRunAsync(log, run.StartedAt, ct).ConfigureAwait(false);
        if (carried is null || combat.ClaimObjectDestruction(character, run.RunId, run.RoomVersion, objectCode) is null)
            return null;

        await RecordRescueAsync(log, carried, ct).ConfigureAwait(false);
        return new QuestAdvance(QuestAdvanceVerdict.Advanced, new QuestTrigger(GrowthSupportRescueRuleService.CompletedProgress));
    }

    public async ValueTask<QuestProgressChange?> ApplyFactAsync(IQuestLog log, QuestProgressFact fact, CancellationToken ct)
    {
        if (fact is not QuestPlacedObjectDestroyed placed
            || !GrowthSupportRescueRuleService.IsRescueObject(placed.ObjectCode, isRuntimePlacement: true, placed.ParticipantCount)
            || await PendingInRunAsync(log, placed.RunStartedAt, ct).ConfigureAwait(false) is not { } carried)
            return null;
        await RecordRescueAsync(log, carried, ct).ConfigureAwait(false);
        return new(carried.QuestId, unchecked((uint)carried.TriggerValue), GrowthSupportRescueRuleService.CompletedProgress);
    }

    private static async ValueTask<CarriedQuest?> PendingInRunAsync(IQuestLog log, DateTimeOffset startedAt, CancellationToken ct)
    {
        var carried = await log.FindCarriedAsync(GrowthSupportRescueRuleService.QuestId, ct).ConfigureAwait(false);
        if (carried is null || !GrowthSupportRescueRuleService.IsPending(carried.TriggerValue)) return null;

        var acceptedAt = await log.AcceptedAtAsync(carried, ct).ConfigureAwait(false);
        return GrowthSupportRescueRuleService.WasAcceptedByRunStart(acceptedAt, startedAt) ? carried : null;
    }

    private static async ValueTask RecordRescueAsync(IQuestLog log, CarriedQuest carried, CancellationToken ct)
    {
        if (!await log.RecordProgressAsync(carried, GrowthSupportRescueRuleService.CompletedProgress, ct).ConfigureAwait(false))
            throw new InvalidDataException("Growth Support rescue quest changed before recording the rescue.");
    }

    private ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        rules.IsConfigured
            ? events.IsOpenAsync<GrowthSupportEvent>(at, ct) : ValueTask.FromResult(false);
}
