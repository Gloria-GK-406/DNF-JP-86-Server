using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.UseStackable;

namespace Dfo.Server.Protocol.Game.Bingo;

/// <summary>An opened box keeps the ordinary slot frames and follows them with the board.</summary>
internal sealed class BingoBoxFrames : IStackableUseOutcomeFrames
{
    public Type OutcomeType => typeof(BingoBoxOpened);

    public IEnumerable<IGameServerMessage> Compose(ItemUseOutcome outcome, UseStackableResponse response,
        IReadOnlyList<IGameServerMessage> standard) =>
        [.. standard, .. BingoNativeFrames.Opened(((BingoBoxOpened)outcome).Result)];
}
