using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EntryInventory;

/// <summary>What the entry inventory slice registers; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class EntryInventoryRegistration
{
    internal static IServiceCollection AddEntryInventorySlice(this IServiceCollection services) =>
        services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>()
            .AddSessionEntryParticipant<DailyRefillEntryParticipant>();
}
