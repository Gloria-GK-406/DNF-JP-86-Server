using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Sessions.Lifecycle;

/// <summary>How a domain registers what it does when a selected session leaves.</summary>
internal static class SessionDepartureParticipantRegistration
{
    /// <summary>Registers <typeparamref name="TParticipant"/> once, from the registration of the domain that owns it.</summary>
    /// <remarks>A participant is a stateless singleton: what one departure samples travels in the action it returns.</remarks>
    internal static IServiceCollection AddSessionDepartureParticipant<TParticipant>(this IServiceCollection services)
        where TParticipant : class, ISessionDepartureParticipant
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISessionDepartureParticipant, TParticipant>());
        return services;
    }
}
