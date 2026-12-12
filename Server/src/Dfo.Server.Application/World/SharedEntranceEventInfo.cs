using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.World;

internal static class SharedEntranceEventInfo
{
    // Companion identity in the native 69/75 gate, shared by Southern Dale, Tau Kingdom and Kronos.
    public static ManagedEventCalendarRow Marker { get; } = ManagedEventCalendarRow.Marker(69);
}
