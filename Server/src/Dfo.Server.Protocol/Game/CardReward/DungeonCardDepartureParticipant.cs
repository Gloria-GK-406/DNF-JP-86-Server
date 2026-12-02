using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.Dungeons.Departure;

namespace Dfo.Server.Protocol.Game.CardReward;

/// <summary>Cancels the pending card presentation of the members leaving a run.</summary>
/// <remarks>
/// Party return and give-up cancel before the write so a failed departure cannot leave an automatic award pending.
/// The return timer cancels after the run ends.
/// </remarks>
internal sealed class DungeonCardDepartureParticipant(IDungeonCardPresentationControl cards) : IDungeonDepartureParticipant
{
    public DungeonDepartureSlot Slot => DungeonDepartureSlots.General;

    public void BeforeWrite(DungeonDeparture departure)
    {
        if (departure.Reason is DungeonDepartureReason.PartyReturn or DungeonDepartureReason.GiveUp)
            Cancel(departure);
    }

    public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken cancellationToken)
    {
        if (departure.Reason == DungeonDepartureReason.ReturnTimer)
            Cancel(departure);
        return ValueTask.CompletedTask;
    }

    private void Cancel(DungeonDeparture departure)
    {
        foreach (var member in departure.Members)
            cards.Cancel(member.Character, departure.Run);
    }
}
