using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class RecommendedClearDomainService(ManagedEventConfigurationDomainService configurations,
    IEventPeriodRuleService periods, IDailyResetRuleService days, RecommendedClearRuleService eligibility,
    IRecommendedClearStore store, IEventService events) : IRecommendedClearDomainService
{
    public async ValueTask RecordAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset settledAt, CancellationToken ct)
    {
        if (run is not { ClearOpen: true, ClearedAt: not null,
                Layout: { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary } }
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account))
            return;

        var configuration = await configurations.ReadAsync(RecommendedClearEvent.Definition, ct).ConfigureAwait(false);
        if (!periods.IsActive(configuration, settledAt)) return;
        var rules = eligibility.Read(configuration);
        if (!await eligibility.IsEligibleAsync(rules, run.Layout.DungeonId, level, ct).ConfigureAwait(false)) return;

        var count = await store.RecordAsync(configuration.SeasonId, character, days.PeriodDay(settledAt),
            run.RunId.Value, rules.Tiers[^1].Clears, ct).ConfigureAwait(false);
        if (count is not { } clears || rules.Tiers.SingleOrDefault(tier => tier.Clears == clears) is not { } reward)
            return;

        // Record the tier in the clear's transaction. Delivery retries independently of settlement.
        var key = FormattableString.Invariant($"recommended-clear:{character.Value}:{run.RunId.Value:N}");
        await events.EnqueueAsync(new RecommendedClearTierEarned(account, character, reward.ItemId,
            reward.Count, key, $"{configuration.Title}·{clears}次"), ct).ConfigureAwait(false);
    }
}

internal sealed record RecommendedClearTierEarned(AccountId Account, CharacterId Character, int ItemId,
    int Count, string DeliveryKey, string Title) : IDomainEvent;

internal sealed class RecommendedClearMailSubscriber(IItemDeliveryDomainService delivery)
    : IDomainEventSubscriber<RecommendedClearTierEarned>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<RecommendedClearTierEarned> message, CancellationToken ct)
    {
        var reward = message.Payload;
        var receipt = await delivery.GrantByMailAsync(reward.Account, reward.Character, [new(reward.ItemId, reward.Count)],
            reward.Title, ct, new(null, reward.DeliveryKey)).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != reward.Count)
            throw new InvalidOperationException("Incomplete recommended clear reward mail.");
    }
}
