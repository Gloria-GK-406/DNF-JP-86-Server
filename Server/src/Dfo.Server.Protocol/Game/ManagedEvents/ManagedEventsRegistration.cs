using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal static class ManagedEventsRegistration
{
    internal static IServiceCollection AddManagedEventsSlice(this IServiceCollection services)
    {
        services.TryAddSingleton<ManagedEventClientProjection>();
        services.AddSessionEntryParticipant<ManagedEventPublishedEntryParticipant>();
        services.AddNotificationHandler<EventsChanged, EventsChangedHandler>();
        services.AddNotificationHandler<TownAreaEntered, EventsChangedHandler>();
        services.AddNotificationHandler<ManagedEventCarriedItemsChanged, EventsChangedHandler>();
        AddNoti<EventInformationMessage>(services);
        AddNoti<ServerEventBaselineMessage>(services);
        AddNoti<ScheduledDungeonStateMessage>(services);
        AddNoti<ScheduledActivityStateMessage>(services);
        AddNoti<ScheduledQuestStateMessage>(services);
        return services;
    }

    internal static IServiceCollection AddManagedEventClientParticipant<T>(this IServiceCollection services,
        params ManagedEventClientPlacement[] placements) where T : class, IManagedEventClientParticipant
    {
        if (placements.Length == 0 || placements.Any(x => !Enum.IsDefined(x.Anchor))
            || placements.Select(x => x.Anchor).Distinct().Count() != placements.Length)
            throw new InvalidOperationException($"{typeof(T).Name} must declare each client anchor it uses exactly once.");

        // Validate metadata during host composition, without resolving participant services.
        var registrations = services.Select(x => x.ImplementationInstance).OfType<ManagedEventClientRegistration>();
        foreach (var previous in registrations)
        {
            if (previous.ParticipantType == typeof(T))
                throw new InvalidOperationException($"Managed event client participant {typeof(T).Name} is already registered.");

            foreach (var placement in placements)
            foreach (var existing in previous.Placements)
            {
                if (placement.Anchor != existing.Anchor) continue;
                if (placement.Order == existing.Order)
                    throw new InvalidOperationException($"Duplicate order {placement.Order} at managed event client anchor {placement.Anchor}: "
                        + $"{previous.ParticipantType.Name} and {typeof(T).Name}.");
                if (placement.Anchor == ManagedEventClientAnchor.EntryFatigueAcceleration)
                    throw new InvalidOperationException($"Managed event client anchor {placement.Anchor} allows only one participant.");
            }
        }

        var registration = new ManagedEventClientRegistration(typeof(T), placements.ToArray());
        services.AddSingleton(registration);
        services.TryAddSingleton<T>();
        services.AddSingleton(sp => new RegisteredManagedEventClientParticipant(registration, sp.GetRequiredService<T>()));
        return services;
    }

    private static void AddNoti<T>(IServiceCollection services) where T : GameStateSynchronizationMessage, IGameNotiMessage =>
        services.AddGameNotiMessageEncoder<T, GameNotiStateSynchronizationEncoder<T>>();
}

internal sealed record ManagedEventClientRegistration(Type ParticipantType, IReadOnlyList<ManagedEventClientPlacement> Placements);
internal sealed record RegisteredManagedEventClientParticipant(ManagedEventClientRegistration Registration, IManagedEventClientParticipant Participant);
