using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.UseStackable;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

/// <summary>An opened box sends its whole receipt and the board in place of the ordinary slot frames.</summary>
internal sealed class LuckyBalloonBoxFrames : IStackableUseOutcomeFrames
{
    public Type OutcomeType => typeof(LuckyBalloonBoxOpened);

    public IEnumerable<IGameServerMessage> Compose(ItemUseOutcome outcome, UseStackableResponse response,
        IReadOnlyList<IGameServerMessage> standard) =>
        response.OpeningReceipt is { } receipt
            ? [.. GameInventoryDelivery.Notifications(receipt), new LuckyBalloonBoardMessage(((LuckyBalloonBoxOpened)outcome).State)]
            : [];
}
