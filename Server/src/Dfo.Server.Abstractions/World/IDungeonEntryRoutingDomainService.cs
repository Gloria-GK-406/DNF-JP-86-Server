using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>
/// Chooses the gameplay that admits an ordinary-engine entry and enters through it.
/// </summary>
/// <remarks>
/// The order is the routing rule: a dungeon a dedicated gameplay recognises never falls through to
/// mirror, cycle or the hell/normal decision, whatever the request carries. The two towers are
/// separate engines and are chosen before this is consulted.
/// </remarks>
public interface IDungeonEntryRoutingDomainService
{
    DungeonEntryIntent? AuthorizeTownSelection(SelectedSessionIdentity session, int dungeonId,
        bool raidChannel, bool mirror, DungeonEntryIntent? selection);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct);
}

/// <summary>
/// A dungeon whose entry an owner other than the routing's own dungeon kinds settles, such as an activity's own run,
/// keyed by <see cref="DungeonId"/>; dungeon IDs are unique among routes. The routing asks it at one fixed place in
/// its order, behind the dungeon kinds it settles itself.
/// </summary>
public interface IDungeonEntryRoute
{
    int DungeonId { get; }

    /// <summary>
    /// The selection a town request for this dungeon stands for, given the town area the session stands in; outside a
    /// raid channel or mirror request only.
    /// </summary>
    DungeonEntryIntent? AuthorizeTownSelection(TownAreaKey? standing, DungeonEntryIntent? selection) => selection;

    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct);
}
