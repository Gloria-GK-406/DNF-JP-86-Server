namespace Dfo.Server.Protocol.Game.Dungeons.Departure;

/// <summary>A place in the dungeon departure order.</summary>
/// <remarks>
/// Compared by reference: a slot is known only when it is one of <see cref="DungeonDepartureSlots.Ordered"/>, and
/// a participant naming any other is refused when the coordinator is built.
/// </remarks>
internal sealed class DungeonDepartureSlot(string name)
{
    public string Name { get; } = name;

    public override string ToString() => Name;
}

/// <summary>The one order of a dungeon departure's finishes.</summary>
/// <remarks>
/// Only finishes with a dependency get a slot of their own. Presentation reads the run's frozen audience to decide
/// who still receives the run's frames, so it runs before <see cref="DeliveryAudience"/> removes the departing
/// members from that audience; removing them first would leave presentation nobody to tell. Everything without a
/// dependency goes into <see cref="General"/>, where order carries no meaning; a new finish without one does not
/// touch this table.
/// </remarks>
internal static class DungeonDepartureSlots
{
    /// <summary>Finishes that read the frozen audience, such as clearing the dungeon buff.</summary>
    public static DungeonDepartureSlot Presentation { get; } = new(nameof(Presentation));

    /// <summary>Finishes that depend on no other.</summary>
    public static DungeonDepartureSlot General { get; } = new(nameof(General));

    /// <summary>Removing departing members from the frozen audience; always last.</summary>
    public static DungeonDepartureSlot DeliveryAudience { get; } = new(nameof(DeliveryAudience));

    public static IReadOnlyList<DungeonDepartureSlot> Ordered { get; } = [Presentation, General, DeliveryAudience];
}
