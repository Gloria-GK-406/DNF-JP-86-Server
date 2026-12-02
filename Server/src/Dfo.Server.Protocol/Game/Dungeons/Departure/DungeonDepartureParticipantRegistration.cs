using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.Dungeons.Departure;

/// <summary>How a protocol slice registers what it finishes when characters leave a dungeon run.</summary>
internal static class DungeonDepartureParticipantRegistration
{
    /// <summary>Registers <typeparamref name="TParticipant"/> once, from the registration of the slice that owns it.</summary>
    /// <remarks>A participant is a stateless singleton: everything one departure needs travels in its value.</remarks>
    internal static IServiceCollection AddDungeonDepartureParticipant<TParticipant>(this IServiceCollection services)
        where TParticipant : class, IDungeonDepartureParticipant
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonDepartureParticipant, TParticipant>());
        return services;
    }
}
