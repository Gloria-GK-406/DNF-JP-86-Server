using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// A paid clear counts toward the registered phoenix weapon. The client participant refreshes only on the
/// activity's own configuration change, so a clear pushes nothing.
/// </summary>
internal sealed class PhoenixWeaponClearSubscriber(IPhoenixWeaponDomainService phoenix, IEventService events)
    : ManagedEventClearProgressSubscriber<PhoenixWeaponEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await phoenix.RecordClearAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
