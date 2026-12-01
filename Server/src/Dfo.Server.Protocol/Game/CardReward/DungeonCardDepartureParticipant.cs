using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.Dungeons.Departure;

namespace Dfo.Server.Protocol.Game.CardReward;

/// <summary>Cancels the pending card presentation of the members leaving a run.</summary>
/// <remarks>
/// Applies to <see cref="DungeonDepartureReason.PartyReturn"/>, <see cref="DungeonDepartureReason.GiveUp"/> and
/// <see cref="DungeonDepartureReason.ReturnTimer"/>; the other paths cancel no card today (the spec's finish
/// matrix). Every member, whether or not it ended, as those paths cancel today.
/// Needs no snapshot, and cancelling what is not scheduled does nothing.
/// </remarks>
internal sealed class DungeonCardDepartureParticipant(IDungeonCardPresentationControl cards) : IDungeonDepartureParticipant
{
    public DungeonDepartureSlot Slot => DungeonDepartureSlots.General;

    public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(departure);
        if (departure.Reason is not (DungeonDepartureReason.PartyReturn or DungeonDepartureReason.GiveUp
            or DungeonDepartureReason.ReturnTimer))
            return ValueTask.CompletedTask;

        foreach (var member in departure.Members)
            cards.Cancel(member.Character, departure.Run);
        return ValueTask.CompletedTask;
    }
}
