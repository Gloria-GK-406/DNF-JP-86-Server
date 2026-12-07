using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportLevelSubscriber(IEventPersistence events, GrowthSupportLevelRewardRuleService rules,
    ICharacterTable characters, ICharacterConditionTable conditions, IGrowthSupportPersistence rewards,
    IItemDeliveryDomainService delivery) : IDomainEventSubscriber<CharacterLevelChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterLevelChanged> message, CancellationToken ct)
    {
        var change = message.Payload;
        var configuration = await events.ConfigurationAsync(GrowthSupportEvent.Definition.EventId, ct).ConfigureAwait(false);
        if (configuration is null) return;

        var crossed = rules.CrossedRewards(configuration, change.Before, change.After, message.OccurredAt);
        if (crossed.Length == 0) return;

        var character = change.CharacterId;
        if (await characters.FindOwnerAsync(character, ct).ConfigureAwait(false) is not { } account) return;

        var condition = await conditions.FindAsync(character, ct).ConfigureAwait(false);
        var roster = await characters.ReadSummariesByAccountAsync(account, ct).ConfigureAwait(false);
        var summary = roster.SingleOrDefault(row => row.CharacterId == character.Value);
        if (!rules.CanRewardCharacter(configuration, summary?.CreatedAtUnixSeconds, condition?.HardcoreMode, message.OccurredAt))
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
