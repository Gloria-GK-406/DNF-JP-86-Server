using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>How a protocol slice registers what it does when a character is selected.</summary>
internal static class SessionEntryParticipantRegistration
{
    /// <summary>Registers <typeparamref name="TParticipant"/> once, from the registration of the slice that owns it.</summary>
    /// <remarks>A participant is a stateless singleton: everything one entry needs travels in its context.</remarks>
    internal static IServiceCollection AddSessionEntryParticipant<TParticipant>(this IServiceCollection services)
        where TParticipant : class, ISessionEntryParticipant
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISessionEntryParticipant, TParticipant>());
        return services;
    }
}
