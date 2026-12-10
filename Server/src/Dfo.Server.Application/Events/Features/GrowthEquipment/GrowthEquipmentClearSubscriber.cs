using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear scores the registered growth weapon; a scored clear refreshes the character's growth window.
/// </summary>
internal sealed class GrowthEquipmentClearSubscriber(IGrowthEquipmentDomainService growth, IEventService events)
    : ManagedEventClearProgressSubscriber<GrowthEquipmentEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        growth.RecordClearAsync(clear, ct);
}
