using System.Globalization;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportRescueQuest(
    GrowthSupportCapsuleOptions townOptions,
    GrowthSupportPlacementTestOptions placementOptions,
    IEventManagementDomainService events,
    ITownAreaDomainService town,
    ICharacterDailyCounterTable counters,
    IDailyResetRuleService reset,
    TimeProvider clock)
{
    internal const int QuestId = 8520;
    internal const int ObjectCode = 54526;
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

    private ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        townOptions.Enabled && placementOptions.DungeonId > 0
            ? events.IsOpenAsync<GrowthSupportEvent>(at, ct) : ValueTask.FromResult(false);

    private string Period(DateTimeOffset at) => reset.PeriodDay(at).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
