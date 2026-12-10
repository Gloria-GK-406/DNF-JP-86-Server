using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class SeriaCommissionDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IEventManagementDomainService management, ISeriaCommissionPersistence progress, IItemDeliveryDomainService delivery,
    IDailyResetRuleService reset, ILotteryRandomSource random)
    : ISeriaCommissionDomainService
{
    private const byte RequiredClears = 3;
    private static ManagedEventDefinition Event => SeriaCommissionEvent.Definition;

    public async ValueTask<bool> NeedsEntryAsync(AccountId account, CharacterId character, int level,
        DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await events.ConfigurationAsync(Event.EventId, ct).ConfigureAwait(false);
        if (configuration is null) return false;
        var current = await progress.FindAsync(configuration.SeasonId, account, ct).ConfigureAwait(false);
        return CanEnter(configuration, current, character, level, now)
            && (current is not null
                || !await progress.HasDrawnAsync(configuration.SeasonId, account, reset.PeriodDay(now), ct).ConfigureAwait(false));
    }

    public async ValueTask<SeriaCommissionEntry?> EnterAsync(AccountId account, CharacterId character, int level,
        DateTimeOffset now, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        var season = configuration.SeasonId;
        var current = await progress.FindAsync(season, account, ct).ConfigureAwait(false);
        if (!CanEnter(configuration, current, character, level, now)) return null;
        if (current is not null)
        {
            // A zero timer disables the A21 expiry check. A resumed expired commission uses one second
            // so the client can close it through its ordinary expiry acknowledgement.
            var seconds = (uint)Math.Max(1, Math.Ceiling((current.Deadline - now).TotalSeconds));
            return new(seconds, current.Clears, false);
        }

        var rules = SeriaCommissionEvent.Rules(configuration);
        if (!await management.IsOpenAsync<SeriaCommissionEvent>(now, ct).ConfigureAwait(false))
            return null;
        if (!await progress.TryRecordDrawAsync(season, account, reset.PeriodDay(now), ct).ConfigureAwait(false)
            || random.NextInt64(100) >= rules.DrawProbabilityPercent)
            return null;

        var personalEnd = now.AddSeconds(rules.DurationSeconds);
        var deadline = configuration.EndsAt!.Value < personalEnd ? configuration.EndsAt.Value : personalEnd;
        if (!await progress.TryStartAsync(season, account, new(character, deadline, rules.CompletionItemId, 0, false), ct)
                .ConfigureAwait(false))
            return null;
        await DeliverAsync(season, account, character, rules.WelcomeItemId, "welcome", "赛丽亚委托答谢礼", ct)
            .ConfigureAwait(false);
        return new((uint)Math.Ceiling((deadline - now).TotalSeconds), 0, true);
    }

    public async ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        DateTimeOffset now, CancellationToken ct)
    {
        if (run is not { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
            || !run.ClearParticipants.Any(member => member.AccountId == account && member.CharacterId == character))
            return;

        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        if (!periods.IsActive(configuration, now)) return;

        var season = configuration.SeasonId;
        var current = await progress.FindAsync(season, account, ct).ConfigureAwait(false);
        if (current is null || current.Character != character || current.Clears >= RequiredClears || current.Deadline <= now)
            return;
        if (await progress.CountClearAsync(season, account, run.RunId.Value, RequiredClears, ct).ConfigureAwait(false)
            && current.Clears == RequiredClears - 1)
            await DeliverAsync(season, account, character, current.CompletionItemId, "complete", "赛丽亚委托完成礼", ct)
                .ConfigureAwait(false);
    }

    public async ValueTask<bool> CheckAsync(AccountId account, CharacterId character, bool completed,
        DateTimeOffset now, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var configuration = await ConfigurationAsync(ct).ConfigureAwait(false);
        var current = await progress.FindAsync(configuration.SeasonId, account, ct).ConfigureAwait(false);
        if (current is null || current.Character != character) return false;
        if (completed) return current.Clears == RequiredClears;
        if (now < current.Deadline) return false;
        if (current.Clears < RequiredClears && !current.ExpiryAcknowledged)
            await progress.AcknowledgeExpiryAsync(configuration.SeasonId, account, ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<EventConfiguration> ConfigurationAsync(CancellationToken ct) =>
        await events.ConfigurationAsync(Event.EventId, ct).ConfigureAwait(false) ?? Event.InitialConfiguration;

    private bool CanEnter(EventConfiguration configuration, SeriaCommissionProgress? current,
        CharacterId character, int level, DateTimeOffset now) =>
        current is null
            ? periods.IsActive(configuration, now) && level >= SeriaCommissionEvent.Rules(configuration).MinimumLevel
            : current.Character == character && current.Clears < RequiredClears && !current.ExpiryAcknowledged
                && (current.Deadline <= now || periods.IsActive(configuration, now));

    private async ValueTask DeliverAsync(string season, AccountId account, CharacterId character, int item,
        string stage, string title, CancellationToken ct)
    {
        var key = $"seria-commission:{season}:{account.Value}:{stage}";
        var receipt = await delivery.GrantByMailAsync(account, character, [new(item, 1)], title, ct,
            new(MailDeliveryKey: key)).ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Seria commission reward was not delivered in one mail.");
    }
}
