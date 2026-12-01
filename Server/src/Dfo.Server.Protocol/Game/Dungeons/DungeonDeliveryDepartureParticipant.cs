using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.Dungeons.Departure;

namespace Dfo.Server.Protocol.Game.Dungeons;

/// <summary>Removes departing members from the run's frozen delivery audience.</summary>
/// <remarks>
/// Applies to every reason. For <see cref="DungeonDepartureReason.ReturnTimer"/> and
/// <see cref="DungeonDepartureReason.AntonRaidMember"/> every member is removed: the timer hands over the whole
/// frozen audience of a run that is gone, and an Anton raid member leaves the audience even when no departure step
/// ran or the run no longer exists. For every other reason only the members that ended, since a member the step did
/// not release is still in the run and still receives its traffic (the spec's finish matrix). Needs no snapshot,
/// and removing a member that is gone does nothing.
/// </remarks>
internal sealed class DungeonDeliveryDepartureParticipant(DungeonRunDeliveryRegistry registry) : IDungeonDepartureParticipant
{
    public DungeonDepartureSlot Slot => DungeonDepartureSlots.DeliveryAudience;

    public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(departure);
        var everyone = departure.Reason is DungeonDepartureReason.ReturnTimer or DungeonDepartureReason.AntonRaidMember;
        foreach (var member in departure.Members)
            if (everyone || member.Ended)
                registry.RemoveParticipant(departure.Run, member.Character);
        return ValueTask.CompletedTask;
    }
}
