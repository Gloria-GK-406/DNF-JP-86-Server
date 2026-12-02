using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Dungeons.Departure;

namespace Dfo.Server.Protocol.Game.CharacterBuffs;

/// <summary>Clears the dungeon buff of the members a departure released.</summary>
/// <remarks>
/// Applies to <see cref="DungeonDepartureReason.PartyReturn"/>, <see cref="DungeonDepartureReason.GiveUp"/>,
/// <see cref="DungeonDepartureReason.PartyLeave"/>, <see cref="DungeonDepartureReason.ReturnTimer"/>,
/// <see cref="DungeonDepartureReason.NewRun"/> and <see cref="DungeonDepartureReason.ReturnToSelection"/>; the
/// other paths clear no buff today (the spec's finish matrix). Needs the run snapshot, since the buff is a fact of
/// the run's layout and mode. Of the members, only those that ended, have a session, and whose session is in the
/// world. <see cref="DungeonDepartureReason.ReturnTimer"/>, <see cref="DungeonDepartureReason.NewRun"/> and
/// <see cref="DungeonDepartureReason.ReturnToSelection"/> take their members from the run's frozen audience, so
/// for them the session must also still be in it, read before <see cref="DungeonDepartureSlots.DeliveryAudience"/>
/// removes it. The other three clear the current session their path names, whether or not the audience froze it.
/// </remarks>
internal sealed class DungeonBuffDepartureParticipant(
    DungeonRunDeliveryRegistry registry, ISelectedSessionDomainService sessions) : IDungeonDepartureParticipant
{
    public DungeonDepartureSlot Slot => DungeonDepartureSlots.Presentation;

    public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(departure);
        ArgumentNullException.ThrowIfNull(context);
        if (!AppliesTo(departure.Reason) || departure.Snapshot is not { } run) return ValueTask.CompletedTask;

        var audience = FromFrozenAudience(departure.Reason) ? registry.Find(departure.Run) : null;
        foreach (var member in departure.Members)
        {
            if (!member.Ended || member.Session is not { } session
                || (audience is not null && !audience.Contains(session)) || !sessions.IsInWorld(session))
                continue;
            var frames = DungeonBuffProjection.ClearFrames(run, member.Character);
            if (frames.Count > 0) context.Send(session, frames);
        }
        return ValueTask.CompletedTask;
    }

    private static bool AppliesTo(DungeonDepartureReason reason) => reason is DungeonDepartureReason.PartyReturn
        or DungeonDepartureReason.GiveUp or DungeonDepartureReason.PartyLeave || FromFrozenAudience(reason);

    private static bool FromFrozenAudience(DungeonDepartureReason reason) => reason is DungeonDepartureReason.ReturnTimer
        or DungeonDepartureReason.NewRun or DungeonDepartureReason.ReturnToSelection;
}
