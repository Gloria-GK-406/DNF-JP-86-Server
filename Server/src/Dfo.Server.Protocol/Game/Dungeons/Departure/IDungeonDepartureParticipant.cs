using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.Dungeons.Departure;

/// <summary>One finish a protocol slice runs when characters leave a dungeon run.</summary>
/// <remarks>
/// The participant itself declares, in code, which reasons it applies to and which members it finishes. It never
/// sees a transaction, a work unit or an outbox. The pre-write phase applies runtime effects only. After the
/// departure commits, frames go through <see cref="IDungeonDepartureContext"/>. Running either phase again for
/// the same departure must change nothing more.
/// </remarks>
internal interface IDungeonDepartureParticipant
{
    /// <summary>Where this participant runs; it must be one of <see cref="DungeonDepartureSlots.Ordered"/>.</summary>
    DungeonDepartureSlot Slot { get; }

    /// <summary>Applies only runtime effects that must precede the departure write.</summary>
    void BeforeWrite(DungeonDeparture departure) { }

    ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken);
}

/// <summary>Where a participant hands over the frames it wants delivered.</summary>
/// <remarks>Deliberately without any transaction, work unit or outbox.</remarks>
internal interface IDungeonDepartureContext
{
    /// <summary>
    /// Hands over frames for <paramref name="session"/>'s connection, registered in this order only if the
    /// participant completes.
    /// </summary>
    void Send(SelectedSessionIdentity session, IReadOnlyList<IGameServerMessage> frames);
}
