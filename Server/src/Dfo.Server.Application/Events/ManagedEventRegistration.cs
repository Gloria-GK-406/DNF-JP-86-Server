using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class ManagedEventRegistration
{
    internal static IServiceCollection AddManagedEvent<T>(this IServiceCollection services)
        where T : class, IManagedEventDeclaration
    {
        var definition = T.Definition;
        var owner = typeof(T).Name;
        if (definition is null || definition.EventId <= 0 || string.IsNullOrWhiteSpace(definition.TypeKey)
            || definition.TypeKey != definition.TypeKey.Trim() || definition.InitialConfiguration is null)
            throw new InvalidOperationException($"Incomplete managed event declaration: {owner}.");
        if (definition.DefaultNewSeasonDurationDays is { } days && (days <= 0 || !definition.SupportsNewSeason))
            throw new InvalidOperationException($"Invalid new-season enable preset: {owner}.");

        try
        {
            ManagedEventConfigurationDomainService.ValidateInitialConfiguration(definition.InitialConfiguration);
        }
        catch (ArgumentException error)
        {
            throw new InvalidOperationException(
                $"Invalid initial configuration for managed event '{definition.TypeKey}' ({definition.EventId}, {owner}).", error);
        }

        // Definitions are available during ConfigureServices, before the host resolves any services.
        var previous = services.Select(service => service.ImplementationInstance).OfType<DeclarationRegistration>();
        foreach (var entry in previous)
        {
            if (entry.Definition.EventId == definition.EventId)
                throw new InvalidOperationException(
                    $"Duplicate managed event ID {definition.EventId}: '{entry.Definition.TypeKey}' and '{definition.TypeKey}'.");
            if (StringComparer.Ordinal.Equals(entry.Definition.TypeKey, definition.TypeKey))
                throw new InvalidOperationException(
                    $"Duplicate managed event type key '{definition.TypeKey}': IDs {entry.Definition.EventId} and {definition.EventId}.");

            ValidateScheduledOrders(entry.Definition, definition);
        }

        services.AddSingleton(new DeclarationRegistration(definition));
        services.AddSingleton<T>();
        services.AddSingleton(sp => new RegisteredManagedEvent(typeof(T), definition, sp.GetRequiredService<T>()));
        return services;
    }

    private static void ValidateScheduledOrders(ManagedEventDefinition registered, ManagedEventDefinition incoming)
    {
        if (registered.ScheduledTargets is not { } previous || incoming.ScheduledTargets is not { } current) return;

        RequireUnique("scheduled dungeon", previous.Dungeons?.Order, current.Dungeons?.Order);
        RequireUnique("scheduled activity", previous.Activities?.Order, current.Activities?.Order);
        RequireUnique("scheduled quest", previous.Quests?.Order, current.Quests?.Order);

        void RequireUnique(string frameKind, int? previousOrder, int? currentOrder)
        {
            if (currentOrder is { } order && previousOrder == order)
                throw new InvalidOperationException(
                    $"Duplicate managed event {frameKind} order {order}: '{registered.TypeKey}' and '{incoming.TypeKey}'.");
        }
    }

    private sealed record DeclarationRegistration(ManagedEventDefinition Definition);
}

internal sealed class RegisteredManagedEvent(Type declarationType, ManagedEventDefinition definition, object behavior)
{
    public Type DeclarationType { get; } = declarationType;
    public ManagedEventDefinition Definition { get; } = definition;
    public IManagedEventParameters? Parameters { get; } = behavior as IManagedEventParameters;
    public IManagedEventActivationCheck? Activation { get; } = behavior as IManagedEventActivationCheck;
    public IManagedEventConfigurationConstraint? ConfigurationConstraint { get; } = behavior as IManagedEventConfigurationConstraint;
    public IManagedEventSeasonReset? SeasonReset { get; } = behavior as IManagedEventSeasonReset;
    public IManagedEventInfoContribution? Information { get; } = behavior as IManagedEventInfoContribution;
}
