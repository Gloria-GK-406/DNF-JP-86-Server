using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportRescueQuest(
    GrowthSupportRescueRuleService rules,
    IEventManagementDomainService events,
    ITownAreaDomainService town,
    ICharacterDailyCounterTable counters,
    IDungeonRunCombatDomainService combat,
    TimeProvider clock)
{
    private const string CounterKey = "growth-support.rescue-quest";

    public bool AtAcceptanceNpc(CharacterId character) => GrowthSupportRescueRuleService.IsAcceptanceArea(town.Find(character)?.Area);

    public async ValueTask<bool> CanOfferAsync(CharacterId character, CancellationToken ct)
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

    public async ValueTask<bool> TryApplyNativeReportAsync(AccountId account, IQuestLog log, CancellationToken ct)
    {
        var character = log.CharacterId;
        var run = combat.Find(character);
        if (run is null || GrowthSupportRescueRuleService.ReportTarget(run, account, character) is not { } objectCode)
            return false;

        var carried = await PendingInRunAsync(log, run.StartedAt, ct).ConfigureAwait(false);
        if (carried is null || combat.ClaimObjectDestruction(character, run.RunId, run.RoomVersion, objectCode) is null)
            return false;

        await RecordRescueAsync(log, carried, ct).ConfigureAwait(false);
        return true;
    }

    internal static async ValueTask<CarriedQuest?> PendingInRunAsync(IQuestLog log, DateTimeOffset startedAt, CancellationToken ct)
    {
        var carried = await log.FindCarriedAsync(GrowthSupportRescueRuleService.QuestId, ct).ConfigureAwait(false);
        if (carried is null || !GrowthSupportRescueRuleService.IsPending(carried.TriggerValue)) return null;

        var acceptedAt = await log.AcceptedAtAsync(carried, ct).ConfigureAwait(false);
        return GrowthSupportRescueRuleService.WasAcceptedByRunStart(acceptedAt, startedAt) ? carried : null;
    }

    internal static async ValueTask RecordRescueAsync(IQuestLog log, CarriedQuest carried, CancellationToken ct)
    {
        if (!await log.RecordProgressAsync(carried, GrowthSupportRescueRuleService.CompletedProgress, ct).ConfigureAwait(false))
            throw new InvalidDataException("Growth Support rescue quest changed before recording the rescue.");
    }

    private ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        rules.IsConfigured
            ? events.IsOpenAsync<GrowthSupportEvent>(at, ct) : ValueTask.FromResult(false);
}
