using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>Why characters leave a dungeon run: exactly one value per departure path.</summary>
/// <remarks>
/// A finish that applies to only some members of one path decides that from the member facts
/// (<see cref="DungeonDepartingMember.Ended"/>, <see cref="DungeonDepartingMember.Session"/>), never from a reason
/// invented to tell those members apart.
/// </remarks>
public enum DungeonDepartureReason
{
    /// <summary>A party member answered the party return (EPLP) and the party leaves the run.</summary>
    PartyReturn,

    /// <summary>A member gave up the run.</summary>
    GiveUp,

    /// <summary>A member left the party while in the run.</summary>
    PartyLeave,

    /// <summary>The clear or wipe return timer ran out.</summary>
    ReturnTimer,

    /// <summary>Members entered a new run and leave the one they were still in.</summary>
    NewRun,

    /// <summary>An entry was aborted after its run had been created.</summary>
    EntryAbort,

    /// <summary>Members returned to the town or to dungeon selection.</summary>
    ReturnToSelection,

    /// <summary>A member left an Anton raid run.</summary>
    AntonRaidMember,

    /// <summary>The guardian altar deadline sent a member back.</summary>
    GuardianAltarReturn,

    /// <summary>The member's selected session left: disconnect, return to selection, or a replacing selection.</summary>
    SessionDeparture,
}

/// <summary>One character a departure is about.</summary>
/// <param name="Character">The departing character.</param>
/// <param name="Session">
/// The session the path knows for the character, or null when it has none, such as an aborted entry whose
/// sessions were never frozen.
/// </param>
/// <param name="Ended">Whether this departure's domain step actually released the character from the run.</param>
public sealed record DungeonDepartingMember(CharacterId Character, SelectedSessionIdentity? Session, bool Ended);

/// <summary>A departure from one dungeon run, as its path hands it over.</summary>
/// <param name="Snapshot">The run sampled by the path for this phase, if available.</param>
public sealed record DungeonDeparture(
    DungeonRunId Run,
    DungeonDepartureReason Reason,
    DungeonRunState? Snapshot,
    IReadOnlyList<DungeonDepartingMember> Members);

/// <summary>The one entry through which a path finishes characters leaving a dungeon run.</summary>
/// <remarks>
/// Not a domain service: the finishes it runs are protocol delivery and presentation, which is why every path,
/// in Application as in Protocol, reaches them only through this contract.
/// </remarks>
public interface IDungeonDepartureTrigger
{
    /// <summary>Runs presentation work that must take effect before the departure write unit opens.</summary>
    /// <remarks>Only runtime effects belong here. They stay applied even if the departure write rolls back.</remarks>
    void BeforeWrite(DungeonDeparture departure);

    /// <summary>Runs every finish that applies to <paramref name="departure"/>.</summary>
    /// <remarks>
    /// Called only after the domain departure has committed, or after an abort that needs no transaction has
    /// succeeded; a departure that rolled back is never triggered. Every finish runs even when another fails;
    /// the failures are thrown once all of them have run, and the committed domain departure stays as it is.
    /// </remarks>
    /// <exception cref="AggregateException">More than one finish failed; a single failure is thrown as it is.</exception>
    ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken);
}
