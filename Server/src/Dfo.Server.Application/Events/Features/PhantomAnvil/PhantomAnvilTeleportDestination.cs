using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

/// <summary>The Phantom Anvil teleport potion lands below the event NPC while the event places it.</summary>
internal sealed class PhantomAnvilTeleportDestination(IPhantomAnvilDomainService anvil) : INpcTeleportDestination
{
    public int NpcId => PhantomAnvilEvent.Entrance.Position.NpcId;

    public ValueTask<CharacterPositionState?> DestinationAsync(int itemId, byte townId, DateTimeOffset at, CancellationToken ct) =>
        anvil.TeleportDestinationAsync(itemId, NpcId, townId, at, ct);
}
