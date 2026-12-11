using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>A refused town crossing; <see cref="Explanation"/> is what the owner of the town tells the player.</summary>
/// <param name="Explanation">
/// Set for <see cref="TownCrossingRefusal.TownAccess"/>, whose wording belongs to the participant that refused.
/// </param>
public sealed record TownCrossingDenial(TownCrossingRefusal Reason, string? Explanation = null);

/// <summary>What a crossing stores as the character's return point while it is in a participant's town.</summary>
public enum TownReturnPoint
{
    /// <summary>The ordinary town rules decide.</summary>
    Ordinary,

    /// <summary>
    /// The return point stored before entering is kept, on every crossing into or inside the town and when the
    /// position is saved.
    /// </summary>
    Kept,

    /// <summary>
    /// A crossing in stores the area it came from; a move inside stores nothing. The position itself is saved as
    /// usual.
    /// </summary>
    EnteredFrom,
}

/// <summary>
/// The fixed facts of a participant's town that placement and town moves use without asking the participant, keyed by
/// <see cref="TownId"/>. Registered together with the town's <see cref="ITownAccessParticipant"/>.
/// </summary>
/// <remarks>
/// Kept apart from the participant so that placement, which character persistence depends on, never resolves the
/// services a participant reads.
/// </remarks>
public sealed record TownAccessRules(byte TownId)
{
    public TownReturnPoint ReturnPoint { get; init; }

    /// <summary>Whether characters in the town see each other; false keeps each one alone.</summary>
    public bool SharesTownPresence { get; init; } = true;

    /// <summary>Each account has its own copy of the town's areas.</summary>
    public bool InstancedPerAccount { get; init; }
}

/// <summary>
/// Who may cross into or out of a town an owner other than the town rules governs, such as an activity's own town,
/// keyed by <see cref="TownId"/>. Town IDs are unique among participants, and each has its <see cref="TownAccessRules"/>.
/// </summary>
public interface ITownAccessParticipant
{
    byte TownId { get; }

    /// <summary>
    /// Why a crossing that lands in this town, from another town or from inside it, is refused; null admits it.
    /// </summary>
    ValueTask<string?> RefuseArrivalAsync(SelectedSessionIdentity session, CharacterPositionState standing, byte areaId,
        CancellationToken ct);

    /// <summary>Why a crossing from this town to another is refused; null admits it.</summary>
    /// <param name="returnPoint">The return point stored for the character, or null when none is stored.</param>
    ValueTask<string?> RefuseDepartureAsync(SelectedSessionIdentity session, CharacterPositionState? returnPoint, byte townId,
        byte areaId, CancellationToken ct);
}
