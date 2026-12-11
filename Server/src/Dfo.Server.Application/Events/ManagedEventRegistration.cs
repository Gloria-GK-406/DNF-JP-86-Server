using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static partial class ManagedEventRegistration
{
    [GeneratedRegex("^[A-Z][A-Za-z0-9]*$")]
    private static partial Regex SectionName();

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
        ValidateSurfaces(typeof(T), definition);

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
            ValidateSharedSurfaces(entry.Definition, definition);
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

    private static void ValidateSurfaces(Type declarationType, ManagedEventDefinition definition)
    {
        var key = definition.TypeKey;
        if (!definition.Calendar.IsEmpty && typeof(IManagedEventInfoContribution).IsAssignableFrom(declarationType))
            throw new InvalidOperationException(
                $"Managed event '{key}' declares calendar rows and also contributes them in code; keep one source.");

        var calendarIds = new HashSet<int>();
        foreach (var row in definition.Calendar)
        {
            var id = row.ClientEventId ?? definition.EventId;
            if (id is <= 0 or > ushort.MaxValue || !calendarIds.Add(id))
                throw new InvalidOperationException($"Invalid or repeated calendar identity {id} in managed event '{key}'.");
            if (row.ClientSettings.Length > 12)
                throw new InvalidOperationException($"Calendar row {id} of '{key}' has more than twelve client settings.");
            if (!row.HasDetail && (row.LinkKey.Length != 0 || !row.ClientSettings.IsEmpty))
                throw new InvalidOperationException($"Calendar marker {id} of '{key}' cannot carry a link or client settings.");
        }

        var placements = new HashSet<(byte, byte, int)>();
        foreach (var npc in definition.TownNpcs)
            if (!placements.Add(NpcKey(npc)))
                throw new InvalidOperationException($"Repeated town NPC {npc.Placement.Position.NpcId} in managed event '{key}'.");
        var placesNpcs = !definition.TownNpcs.IsEmpty || typeof(IManagedEventDynamicSurface).IsAssignableFrom(declarationType);
        if ((definition.TownNpcsAwaitConfiguration || !definition.TownNpcsOpenWith.IsEmpty) && !placesNpcs)
            throw new InvalidOperationException($"Managed event '{key}' qualifies town NPCs but places none.");
        if (definition.TownNpcsOpenWith.Any(id => id <= 0 || id == definition.EventId)
            || definition.TownNpcsOpenWith.Distinct().Count() != definition.TownNpcsOpenWith.Length)
            throw new InvalidOperationException($"Invalid or repeated linked event for the town NPCs of '{key}'.");

        if (definition.ControlledContent is { } content)
        {
            RequireContent("dungeon", content.Dungeons);
            RequireContent("quest", content.Quests);
            RequireContent("town", content.Towns);
            if (definition.ScheduledTargets?.Dungeons?.Targets.Except(content.Dungeons).FirstOrDefault() is > 0 and var dungeon)
                throw new InvalidOperationException($"Scheduled dungeon {dungeon} of '{key}' is not controlled content.");
            if (definition.ScheduledTargets?.Quests?.Targets.Except(content.Quests).FirstOrDefault() is > 0 and var quest)
                throw new InvalidOperationException($"Scheduled quest {quest} of '{key}' is not controlled content.");
        }

        if (definition.Deployment is { } deployment)
        {
            if (!SectionName().IsMatch(deployment.Section))
                throw new InvalidOperationException($"Deployment section '{deployment.Section}' of '{key}' must be a PascalCase name.");
            if (deployment.SwitchedSurfaces.Distinct().Count() != deployment.SwitchedSurfaces.Length)
                throw new InvalidOperationException($"Repeated deployment switch in managed event '{key}'.");
            if (deployment.SwitchedSurfaces.Contains(ManagedEventSurface.TownNpc) && !placesNpcs)
                throw new InvalidOperationException($"Managed event '{key}' switches town NPCs but places none.");
            foreach (var (surface, name) in deployment.Fallbacks)
                if (!deployment.SwitchedSurfaces.Contains(surface) || !SectionName().IsMatch(name)
                    || name == $"Enable{surface}")
                    throw new InvalidOperationException(
                        $"Deployment fallback '{name}' of '{key}' must be another PascalCase key for a switched surface.");
        }

        void RequireContent(string kind, ImmutableArray<int> ids)
        {
            if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Length)
                throw new InvalidOperationException($"Invalid or repeated controlled {kind} in managed event '{key}'.");
        }
    }

    private static void ValidateSharedSurfaces(ManagedEventDefinition registered, ManagedEventDefinition incoming)
    {
        // Two open events may send the same marker identity; a detailed row identity has one owner.
        foreach (var row in incoming.Calendar)
        {
            var id = row.ClientEventId ?? incoming.EventId;
            if (registered.Calendar.FirstOrDefault(other => (other.ClientEventId ?? registered.EventId) == id) is { } clash
                && (row.HasDetail || clash.HasDetail))
                throw new InvalidOperationException(
                    $"Calendar identity {id} is declared by '{registered.TypeKey}' and '{incoming.TypeKey}'.");
        }

        var placements = registered.TownNpcs.Select(NpcKey).ToHashSet();
        if (incoming.TownNpcs.FirstOrDefault(npc => placements.Contains(NpcKey(npc))) is { } npcClash)
            throw new InvalidOperationException(
                $"Town NPC {npcClash.Placement.Position.NpcId} is placed by '{registered.TypeKey}' and '{incoming.TypeKey}'.");

        if (registered.ControlledContent is { } previous && incoming.ControlledContent is { } current)
        {
            RequireDisjoint("dungeon", previous.Dungeons, current.Dungeons);
            RequireDisjoint("quest", previous.Quests, current.Quests);
            RequireDisjoint("town", previous.Towns, current.Towns);
        }

        if (registered.Deployment?.Section is { } section && section == incoming.Deployment?.Section)
            throw new InvalidOperationException(
                $"Deployment section '{section}' is used by '{registered.TypeKey}' and '{incoming.TypeKey}'.");

        void RequireDisjoint(string kind, ImmutableArray<int> left,
            ImmutableArray<int> right)
        {
            if (left.Intersect(right).FirstOrDefault() is > 0 and var id)
                throw new InvalidOperationException(
                    $"Controlled {kind} {id} belongs to both '{registered.TypeKey}' and '{incoming.TypeKey}'.");
        }
    }

    private static (byte, byte, int) NpcKey(ManagedEventTownNpc npc) =>
        (npc.Placement.TownId, npc.Placement.AreaId, npc.Placement.Position.NpcId);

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
    public IManagedEventDynamicSurface? DynamicSurface { get; } = behavior as IManagedEventDynamicSurface;
}
