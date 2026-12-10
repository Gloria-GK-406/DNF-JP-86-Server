using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicRoadAccessDomainService(IEventManagementDomainService activities, TimeProvider clock,
    IDailyResetRuleService daily, IUsageQuotaDomainService quotas, IEventService events,
    ICharacterDomainService characters) : IEpicRoadAccessDomainService
{
    public ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        activities.IsOpenAsync<EpicRoadEvent>(at, ct);

    public async ValueTask<bool> TrySpendEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        var period = daily.PeriodDay(at);
        var used = await ReadAsync(owner, period, "entries", ct).ConfigureAwait(false);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        if (!await IsOpenAsync(at, ct).ConfigureAwait(false) || Remaining(used, bonus) == 0)
            return false;
        await events.DirectAsync(new EpicRoadQuotaRecorded(owner, period, "entries", used,
            (used?.UsedCount ?? 0) + 1), ct).ConfigureAwait(false);
        return true;
    }

    private const int BaseEntries = 10;
    private const int MaximumBonus = byte.MaxValue - BaseEntries;

    public async ValueTask<byte?> RemainingAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        if (!await activities.IsOpenAsync<EpicRoadEvent>(at, ct).ConfigureAwait(false)) return null;
        var period = daily.PeriodDay(at);
        var used = await ReadAsync(owner, period, "entries", ct).ConfigureAwait(false);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        return Remaining(used, bonus);
    }

    public async ValueTask<bool> TryAddEntryAsync(AccountId owner, DateTimeOffset at, CancellationToken ct)
    {
        if (!await activities.IsOpenAsync<EpicRoadEvent>(at, ct).ConfigureAwait(false)) return false;
        var period = daily.PeriodDay(at);
        var bonus = await ReadAsync(owner, period, "bonus", ct).ConfigureAwait(false);
        var granted = bonus?.UsedCount ?? 0;
        if (granted >= MaximumBonus) return false;
        await events.DirectAsync(new EpicRoadQuotaRecorded(owner, period, "bonus", bonus, granted + 1), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<bool> CanEnterTownAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await activities.IsOpenAsync<EpicRoadEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false)
        && await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is { Level: >= 17 };

    private ValueTask<UsageQuotaValue?> ReadAsync(AccountId owner, DateOnly period, string counter, CancellationToken ct) =>
        quotas.ReadAccountAsync(owner, UsageQuotaKey.EpicRoad(counter, period), ct);

    private static byte Remaining(UsageQuotaValue? used, UsageQuotaValue? bonus) =>
        checked((byte)Math.Clamp(BaseEntries + (bonus?.UsedCount ?? 0) - (used?.UsedCount ?? 0), 0, byte.MaxValue));
}
