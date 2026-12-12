using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A reinforcement that takes the registered phoenix weapon to the reward level makes the upgrade reward claimable,
/// and the owner's panel is refreshed with the activity's own signal.
/// </summary>
internal sealed class PhoenixWeaponReinforcementSubscriber(IPhoenixWeaponDomainService phoenix, IEventService events)
    : IDomainEventSubscriber<EquipmentReinforced>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<EquipmentReinforced> message, CancellationToken ct)
    {
        if (!await phoenix.RecordReinforcementAsync(message.Payload, ct).ConfigureAwait(false)) return;
        await events.EnqueueAsync(new ManagedEventProgressChanged(message.Payload.Character,
            PhoenixWeaponEvent.Definition.EventId, PhoenixWeaponEvent.UpgradeRewardKind), ct).ConfigureAwait(false);
    }
}
