using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicRoadAccessDomainService(IContentGate gate, TimeProvider clock,
    IDailyResetRuleService daily, IUsageQuotaDomainService quotas, IEventService events,
    ICharacterDomainService characters) : IEpicRoadAccessDomainService
{
    public ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        gate.IsAvailableAsync(GatedContent.Dungeon(IEpicRoadDomainService.DungeonId), at, ct);

    public async ValueTask<bool> TrySpendEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        var period = daily.PeriodDay(at);
        var used = await ReadAsync(owner, period, "entries", ct).ConfigureAwait(false);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        var usedCount = used?.UsedCount ?? 0;
        if (!await IsOpenAsync(at, ct).ConfigureAwait(false)
            || EpicRoadRuleService.RemainingEntries(usedCount, bonus?.UsedCount ?? 0) == 0)
            return false;
        await events.DirectAsync(new EpicRoadQuotaRecorded(owner, period, "entries", used,
            usedCount + 1), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<byte?> RemainingAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        if (!await gate.IsAvailableAsync(GatedContent.Dungeon(IEpicRoadDomainService.DungeonId), at, ct).ConfigureAwait(false)) return null;
        var period = daily.PeriodDay(at);
        var used = await ReadAsync(owner, period, "entries", ct).ConfigureAwait(false);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        return EpicRoadRuleService.RemainingEntries(used?.UsedCount ?? 0, bonus?.UsedCount ?? 0);
    }

    public async ValueTask<bool> TryAddEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        if (!await gate.IsAvailableAsync(GatedContent.Dungeon(IEpicRoadDomainService.DungeonId), at, ct).ConfigureAwait(false)) return false;
        var period = daily.PeriodDay(at);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        var granted = bonus?.UsedCount ?? 0;
        if (!EpicRoadRuleService.CanAddBonusEntry(granted)) return false;
        await events.DirectAsync(new EpicRoadQuotaRecorded(owner, period, "bonus", bonus, granted + 1), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<bool> CanEnterTownAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await gate.IsAvailableAsync(GatedContent.Town(IEpicRoadDomainService.TownId), clock.GetUtcNow(), ct).ConfigureAwait(false)
        && await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is { Level: var level }
        && EpicRoadRuleService.MeetsMinimumLevel(level);

    private ValueTask<UsageQuotaValue?> ReadAsync(AccountId owner, DateOnly period, string counter, CancellationToken ct) =>
        quotas.ReadAccountAsync(owner, UsageQuotaKey.EpicRoad(counter, period), ct);
}
