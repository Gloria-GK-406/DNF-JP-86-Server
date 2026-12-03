using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal static class SharedEntranceEventInfo
{
    // Companion identity in the native 69/75 gate, shared by Southern Dale and Tau Kingdom.
    public static EventInfo Project(EventConfiguration c) =>
        new(69, "", "", "", "", "", c.StartsAt!.Value, c.EndsAt!.Value, "") { HasDetail = false };
}
