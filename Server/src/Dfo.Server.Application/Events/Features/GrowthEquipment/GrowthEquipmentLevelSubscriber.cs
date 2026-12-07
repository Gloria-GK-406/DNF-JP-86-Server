using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthEquipmentLevelSubscriber(ICharacterTable characters,
    IGrowthEquipmentDomainService activity, IEventService events) : IDomainEventSubscriber<CharacterLevelChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterLevelChanged> message, CancellationToken ct)
    {
        var level = message.Payload;
        if (level.After <= level.Before
            || await characters.FindOwnerAsync(level.CharacterId, ct).ConfigureAwait(false) is not { } account
            || !await activity.RecordLevelGainAsync(account, level.CharacterId, level.After - level.Before,
                message.OccurredAt, ct).ConfigureAwait(false))
            return;
        await events.EnqueueAsync(new GrowthEquipmentScoreChanged(level.CharacterId), ct).ConfigureAwait(false);
    }
}

internal sealed record GrowthEquipmentScoreChanged(CharacterId Character) : IDomainEvent;

internal sealed class GrowthEquipmentScoreNotificationSubscriber(IEventService events)
    : IDomainEventSubscriber<GrowthEquipmentScoreChanged>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<GrowthEquipmentScoreChanged> message, CancellationToken ct) =>
        await events.ProjectAsync(new NotificationAudience.TheseCharacters([message.Payload.Character]),
            new EventsChanged(new EventRefreshReason.EventSignal(GrowthEquipmentEvent.Definition.EventId,
                GrowthEquipmentEvent.ScoreRefreshKind)), ct).ConfigureAwait(false);
}
