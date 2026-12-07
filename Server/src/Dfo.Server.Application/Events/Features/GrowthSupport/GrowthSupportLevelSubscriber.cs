using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportLevelSubscriber(IEventPersistence events, IEventPeriodRuleService periods,
    ICharacterTable characters, ICharacterConditionTable conditions, IGrowthSupportPersistence rewards,
    IItemDeliveryDomainService delivery) : IDomainEventSubscriber<CharacterLevelChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterLevelChanged> message, CancellationToken ct)
    {
        var change = message.Payload;
        if (change.After <= change.Before) return;

        var configuration = await events.ConfigurationAsync(GrowthSupportEvent.Definition.EventId, ct).ConfigureAwait(false);
        if (configuration is not { StartsAt: { } starts, State: { } state, UpdatedAt: { } enabledAt }
            || message.OccurredAt.ToUnixTimeMilliseconds() < enabledAt.ToUnixTimeMilliseconds()
            || !periods.IsActive(configuration, message.OccurredAt))
            return;

        var crossed = GrowthSupportEvent.ReadRewards(state)
            .Where(row => change.Before < row.Level && row.Level <= change.After).ToArray();
        if (crossed.Length == 0) return;

        var character = change.CharacterId;
        if (await characters.FindOwnerAsync(character, ct).ConfigureAwait(false) is not { } account
            || await conditions.FindAsync(character, ct).ConfigureAwait(false) is not { HardcoreMode: 0 })
            return;
        var roster = await characters.ReadSummariesByAccountAsync(account, ct).ConfigureAwait(false);
        var summary = roster.SingleOrDefault(row => row.CharacterId == character.Value);
        if (summary is null || summary.CreatedAtUnixSeconds < starts.ToUnixTimeSeconds()
            || summary.CreatedAtUnixSeconds > message.OccurredAt.ToUnixTimeSeconds())
            return;

        foreach (var reward in crossed)
        {
            if (!await rewards.TryRecordRewardAsync(configuration.SeasonId, account, character, reward.Level, ct)
                .ConfigureAwait(false))
                continue;
            var receipt = await delivery.GrantByMailAsync(account, character, [new(reward.ItemId, reward.Count)],
                $"{configuration.Title} Lv{reward.Level}", ct).ConfigureAwait(false);
            if (receipt.MailIds.Count == 0 || receipt.MailedCount != reward.Count)
                throw new InvalidOperationException($"Growth support reward {reward.ItemId} was not mailed in full.");
        }
    }
}
