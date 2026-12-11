using Dfo.Server.Data.Accounts;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Abstractions.Events;

/// <summary>Protocol evidence level (protocol/README.md) for a client signal the declaration relies on.</summary>
public enum ManagedEventEvidence
{
    Hypothesis,
    High,
    Confirmed,
}

/// <summary>Game content that is available only while the managed event is open. Each ID belongs to one event.</summary>
public sealed record ManagedEventControlledContent
{
    public ImmutableArray<int> Dungeons { get; init; } = [];
    public ImmutableArray<int> Quests { get; init; } = [];
    public ImmutableArray<int> Towns { get; init; } = [];
}

/// <summary>
/// One <c>0x006C EVENT_INFO</c> row projected from the managed configuration while the event is open.
/// A marker row (<see cref="HasDetail"/> false) only tells the client that its identity is open.
/// </summary>
public sealed record ManagedEventCalendarRow
{
    /// <summary>The identity the client reads, when it differs from the managed event ID.</summary>
    public int? ClientEventId { get; init; }
    public bool HasDetail { get; init; } = true;
    /// <summary>Marker rows usually send empty notices; the client still reads them for every row.</summary>
    public bool CarriesNotices { get; init; } = true;
    public string LinkKey { get; init; } = "";
    public ImmutableArray<uint> ClientSettings { get; init; } = [];
    /// <summary>Null when the client signal has not been recorded yet.</summary>
    public ManagedEventEvidence? Evidence { get; init; }

    public static ManagedEventCalendarRow Marker(int clientEventId) =>
        new() { ClientEventId = clientEventId, HasDetail = false, CarriesNotices = false };
}

/// <summary>A town NPC the server places with <c>0x027F</c> while the event is open (Document/TownEventNpcVisibility.md).</summary>
public sealed record ManagedEventTownNpc(TownNpcPlacement Placement)
{
    public ManagedEventEvidence? Evidence { get; init; }
}

/// <summary>A client surface that a deployment can switch off independently of the GM schedule.</summary>
public enum ManagedEventSurface
{
    TownNpc,
}

/// <summary>Deployment switches read from <c>&lt;Section&gt;:Enable&lt;Surface&gt;</c>, off unless configured.</summary>
public sealed record ManagedEventDeployment(string Section)
{
    public ImmutableArray<ManagedEventSurface> SwitchedSurfaces { get; init; } = [];

    /// <summary>
    /// A switch left unset takes the value of this sibling key in the same section, for a mode that needs the surface,
    /// such as a native board that cannot work without its NPC.
    /// </summary>
    public ImmutableDictionary<ManagedEventSurface, string> Fallbacks { get; init; } =
        ImmutableDictionary<ManagedEventSurface, string>.Empty;

    public string SwitchKey(ManagedEventSurface surface) => $"{Section}:Enable{surface}";

    public string? FallbackKey(ManagedEventSurface surface) =>
        Fallbacks.TryGetValue(surface, out var name) ? $"{Section}:{name}" : null;
}

/// <summary>
/// The parts of a client surface that depend on configuration or content. Everything else stays in the declaration.
/// </summary>
public interface IManagedEventDynamicSurface
{
    /// <summary>Adjusts or extends the declared calendar rows; called only while the event is open.</summary>
    EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) => declared;

    /// <summary>
    /// Whether the account belongs to the event's audience. Accounts outside it, such as accounts without PC room
    /// eligibility, receive none of its calendar rows.
    /// </summary>
    bool ShowsCalendarTo(AccountId account) => true;

    /// <summary>Content prerequisites for placing this event's town NPCs, beyond the framework's map conflict check.</summary>
    ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => ValueTask.FromResult(true);

    /// <summary>Placements resolved from content for one town area, in addition to the declared ones.</summary>
    ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<TownNpcPlacement>>([]);
}
