using System.Collections.Immutable;
using System.Text.Json;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Abstractions.Events;

/// <summary>Declared without loading content or opening the managed event store, so registration can validate it during host build.</summary>
public interface IManagedEventDeclaration
{
    static abstract ManagedEventDefinition Definition { get; }
}

public sealed record ManagedEventDefinition(int EventId, string TypeKey, EventConfiguration InitialConfiguration,
    bool SupportsNewSeason)
{
    public ManagedEventScheduledTargets? ScheduledTargets { get; init; }
    public int? DefaultNewSeasonDurationDays { get; init; }
    public ManagedEventControlledContent? ControlledContent { get; init; }
    /// <summary>
    /// Every <c>0x006C</c> row the event can send while open; <see cref="IManagedEventDynamicSurface.ProjectCalendar"/>
    /// may choose among them or adjust their text and settings.
    /// </summary>
    public ImmutableArray<ManagedEventCalendarRow> Calendar { get; init; } = [];
    public ImmutableArray<ManagedEventTownNpc> TownNpcs { get; init; } = [];
    /// <summary>
    /// The town NPCs stay with content until the GM first saves this event (or a linked one): the framework sends no
    /// placement or removal for them before that.
    /// </summary>
    public bool TownNpcsAwaitConfiguration { get; init; }
    /// <summary>Other managed events whose open state also shows this event's town NPCs, for an NPC that serves both.</summary>
    public ImmutableArray<int> TownNpcsOpenWith { get; init; } = [];
    public ManagedEventDeployment? Deployment { get; init; }

    public EventInfo DetailedInfo(EventConfiguration configuration, string linkKey) =>
        new(EventId, configuration.Title, configuration.ShortName, configuration.Description,
            configuration.StartNotice, configuration.EndNotice, configuration.StartsAt!.Value,
            configuration.EndsAt!.Value, linkKey);
}

public interface IManagedEventParameters
{
    JsonElement ConfigureParameters(JsonElement? submitted);
    JsonElement? DescribeParameters(EventConfiguration configuration);
}

/// <summary>The activation check can supply event-owned state for the pending enable.</summary>
public sealed record ManagedEventAvailability(string? UnavailableReason, JsonElement? StateToFreeze = null);

public interface IManagedEventActivationCheck
{
    ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct);
}

public interface IManagedEventConfigurationConstraint
{
    ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct);
}

/// <summary>Retires event-owned progress in the same transaction that commits a new season.</summary>
public interface IManagedEventSeasonReset
{
    ValueTask ResetSeasonAsync(CancellationToken ct);
}

/// <summary>
/// Client schedule rows. Dungeon and quest rows list the controlled content in declared order, so each ID is written
/// once; their value is the rows' position among the same frame kind.
/// </summary>
public sealed record ManagedEventScheduledTargets
{
    public int? DungeonOrder { get; init; }
    public ManagedEventScheduledRows<(int Category, int ContentId)>? Activities { get; init; }
    public int? QuestOrder { get; init; }
}

/// <summary>A contribution's position among rows of the same frame kind. Preserve the declared order within Targets.</summary>
public sealed record ManagedEventScheduledRows<T>(int Order, ImmutableArray<T> Targets);
