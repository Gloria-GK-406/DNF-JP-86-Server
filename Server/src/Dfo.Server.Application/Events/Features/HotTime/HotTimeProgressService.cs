using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events.Features.HotTime;

internal sealed class HotTimeProgressService(IEventPersistence events, IEventPeriodRuleService periods,
    IDailyResetRuleService days, IHotTimeProgressStore store, IDomainTransactionAccessor transactions, HotTimeRuleService rules)
{
    public async ValueTask<HotTimePlayerState> ReadAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        var active = periods.IsActive(configuration, at);
        if (!active && configuration.Revision == 0) return default;
        var stored = await store.ReadAsync(character, ct).ConfigureAwait(false);
        var consumed = Current(stored, configuration, days.PeriodDay(at));
        return rules.Read(configuration).State(active, consumed, stored?.HasAttributeProgress == true);
    }

    public async ValueTask<ushort?> ReadNativeConsumedAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        if (!rules.SupportsNativeProgress(rules.Read(configuration))) return null;
        if (!periods.IsActive(configuration, at)) return 0;
        var stored = await store.ReadAsync(character, ct).ConfigureAwait(false);
        return checked((ushort)Current(stored, configuration, days.PeriodDay(at)));
    }

    // The caller supplies the successful debit, including partial debits at the fatigue floor.
    // Both the progress and the resulting recharge join that same SQLite write transaction.
    public async ValueTask<int> AdvanceAsync(CharacterId character, int actuallySpent, DateTimeOffset at, CancellationToken ct)
    {
        if (actuallySpent == 0) return 0;
        if (transactions.Current is not { IsReadOnly: false })
            throw new InvalidOperationException("Hot-time progress requires a writable transaction.");
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        if (!periods.IsActive(configuration, at)) return 0;
        var day = days.PeriodDay(at);
        var stored = await store.ReadAsync(character, ct).ConfigureAwait(false);
        var before = Current(stored, configuration, day);
        if (rules.Read(configuration).Advance(before, actuallySpent, stored?.HasAttributeProgress == true) is not { } advance)
            return 0;
        await store.SaveAsync(character, new(configuration.SeasonId, day, advance.Consumed, advance.HasAttributeProgress), ct)
            .ConfigureAwait(false);
        return advance.Restore;
    }

    private async ValueTask<EventConfiguration> ConfigurationAsync(CancellationToken ct) =>
        await events.ConfigurationAsync(HotTimeEvent.Definition.EventId, ct).ConfigureAwait(false)
        ?? HotTimeEvent.Definition.InitialConfiguration;

    private static int Current(HotTimeProgress? progress, EventConfiguration configuration, DateOnly day) =>
        progress is not null && progress.Season == configuration.SeasonId && progress.Day == day ? progress.Consumed : 0;
}
