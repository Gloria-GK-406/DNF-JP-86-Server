using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events.Features.HotTime;

internal sealed class HotTimeProgressService(IEventPersistence events, IEventPeriodRuleService periods,
    IDailyResetRuleService days, IHotTimeProgressStore store, IDomainTransactionAccessor transactions)
{
    public async ValueTask<HotTimePlayerState> ReadAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        var settings = HotTimeEvent.Settings(configuration);
        var active = periods.IsActive(configuration, at);
        if (!active && configuration.Revision == 0) return default;
        var stored = await store.ReadAsync(character, ct).ConfigureAwait(false);
        var consumed = Current(stored, configuration, days.PeriodDay(at));
        var index = active && consumed <= settings.Limit
            ? Array.FindLastIndex(settings.Stages, stage => consumed >= stage.Threshold) : -1;
        return new(index + 1, index < 0 ? 0 : settings.Stages[index].ExperiencePercent,
            settings.AttributeBuffs ? index + 1 : 0, stored?.HasAttributeProgress == true);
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
        var settings = HotTimeEvent.Settings(configuration);
        var day = days.PeriodDay(at);
        var stored = await store.ReadAsync(character, ct).ConfigureAwait(false);
        var before = Current(stored, configuration, day);
        if (before > settings.Limit) return 0;
        var after = Math.Min(before + actuallySpent, settings.Limit + 1);
        var hasAttributeProgress = stored?.HasAttributeProgress == true
            || settings.AttributeBuffs && after >= settings.Stages[0].Threshold;
        await store.SaveAsync(character, new(configuration.SeasonId, day, after, hasAttributeProgress), ct).ConfigureAwait(false);
        return settings.Stages.Where(stage => stage.Threshold > before && stage.Threshold <= after).Sum(stage => stage.Restore);
    }

    private async ValueTask<EventConfiguration> ConfigurationAsync(CancellationToken ct) =>
        await events.ConfigurationAsync(HotTimeEvent.Definition.EventId, ct).ConfigureAwait(false)
        ?? HotTimeEvent.Definition.InitialConfiguration;

    private static int Current(HotTimeProgress? progress, EventConfiguration configuration, DateOnly day) =>
        progress is not null && progress.Season == configuration.SeasonId && progress.Day == day ? progress.Consumed : 0;
}
