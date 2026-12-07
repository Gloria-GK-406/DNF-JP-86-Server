using System.Globalization;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportRescueQuest(
    GrowthSupportCapsuleOptions townOptions,
    GrowthSupportPlacementTestOptions placementOptions,
    IEventManagementDomainService events,
    ITownAreaDomainService town,
    ICharacterDailyCounterTable counters,
    IDungeonRunCombatDomainService combat,
    IDailyResetRuleService reset,
    TimeProvider clock)
{
    internal const int QuestId = 8520;
    internal const int ObjectCode = 54526;
    internal const byte RescueSelector = 0x10;
    private const string CounterKey = "growth-support.rescue-quest";

    public bool AtQuestNpc(CharacterId character) =>
        town.Find(character)?.Area is { } area
        && area.TownId == GrowthSupportEvent.Guide.TownId && area.AreaId == GrowthSupportEvent.Guide.AreaId;

    public async ValueTask<bool> CanOfferAsync(CharacterId character, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        return await IsOpenAsync(at, ct).ConfigureAwait(false)
            && await counters.FindClaimedPeriodAsync(character, CounterKey, ct).ConfigureAwait(false) != Period(at);
    }

    public async ValueTask<bool> TryHandInAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!AtQuestNpc(character) || !await IsOpenAsync(at, ct).ConfigureAwait(false)) return false;
        var period = Period(at);
        if (await counters.FindClaimedPeriodAsync(character, CounterKey, ct).ConfigureAwait(false) == period) return false;
        return await counters.ClaimAsync(character, CounterKey, period, ct).ConfigureAwait(false) == 1;
    }

    public async ValueTask<bool> TryApplyNativeReportAsync(AccountId account, IQuestLog log, CancellationToken ct)
    {
        var character = log.CharacterId;
        var run = combat.Find(character);
        if (run is null || run.Participants.Count != 1 || run.Participant?.AccountId != account
            || !run.ReadyParticipants.Contains(character)
            || !run.CurrentCellState.Objects.Any(item => item.Object.Code == ObjectCode
                && item.Placement is not null && !item.IsConsumed))
            return false;

        var carried = await PendingInRunAsync(log, run.StartedAt, ct).ConfigureAwait(false);
        if (carried is null || combat.ClaimObjectDestruction(character, run.RunId, run.RoomVersion, ObjectCode) is null)
            return false;

        await RecordRescueAsync(log, carried, ct).ConfigureAwait(false);
        return true;
    }

    internal static async ValueTask<CarriedQuest?> PendingInRunAsync(IQuestLog log, DateTimeOffset startedAt, CancellationToken ct)
    {
        var carried = await log.FindCarriedAsync(QuestId, ct).ConfigureAwait(false);
        return carried is { TriggerValue: > 0 }
            && await log.AcceptedAtAsync(carried, ct).ConfigureAwait(false) <= startedAt ? carried : null;
    }

    internal static async ValueTask RecordRescueAsync(IQuestLog log, CarriedQuest carried, CancellationToken ct)
    {
        if (!await log.RecordProgressAsync(carried, 0, ct).ConfigureAwait(false))
            throw new InvalidDataException("Growth Support rescue quest changed before recording the rescue.");
    }

    private ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        townOptions.Enabled && placementOptions.DungeonId > 0
            ? events.IsOpenAsync<GrowthSupportEvent>(at, ct) : ValueTask.FromResult(false);

    private string Period(DateTimeOffset at) => reset.PeriodDay(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
