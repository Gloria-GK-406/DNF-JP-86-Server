using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.SessionDeparture;

/// <summary>Registers the departure delivery; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class SessionDepartureRegistration
{
    internal static IServiceCollection AddSessionDeparture(this IServiceCollection services)
    {
        services.TryAddSingleton<ISessionDepartureNoticeDelivery, SessionDepartureNoticeDelivery>();
        return services;
    }

    /// <summary>Registers the one projection of <typeparamref name="TNotice"/>, from the slice that owns its frames.</summary>
    internal static IServiceCollection AddSessionDepartureNoticeProjection<TNotice, TProjection>(this IServiceCollection services)
        where TNotice : ISessionDepartureNotice
        where TProjection : SessionDepartureNoticeProjection<TNotice>
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISessionDepartureNoticeProjection, TProjection>());
        return services;
    }
}
