using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.GroundPickup;

internal sealed partial class GameGetItemCommandHandler
{
    private async ValueTask<PickupRollDisplay> PreparePickupRollAsync(GroundPickupDice dice, CharacterId winner,
        CancellationToken token)
    {
        var itemName = await items.ItemNameAsync(dice.ItemId, token).ConfigureAwait(false)
            ?? dice.ItemId.ToString(CultureInfo.InvariantCulture);
        var names = await identities.ReadAsync(dice.Rounds[0].Select(score => score.CharacterId).ToArray(), token)
            .ConfigureAwait(false);

        string Name(CharacterId id) => names.TryGetValue(id, out var identity)
            ? Encoding.UTF8.GetString(identity.Name)
            : id.Value.ToString(CultureInfo.InvariantCulture);

        var scores = dice.Rounds.Select(round =>
            RollNotice(itemName, round.Select(score => (Name(score.CharacterId), score.Points)))).ToArray();
        return new(scores, Name(winner));
    }

    private static GameServerNoticeMessage RollNotice(string itemName, IEnumerable<(string Player, int Points)> rolls)
    {
        var scores = rolls.Select(roll => $"{roll.Player}:{roll.Points.ToString(CultureInfo.InvariantCulture)}点");
        return new($"[Roll] [{itemName}] {string.Join(' ', scores)}", GameServerNoticeModes.ChatLine);
    }

    private sealed record PickupRollDisplay(IReadOnlyList<GameServerNoticeMessage> Scores, string Winner)
    {
        public GameServerNoticeMessage[] WithResult(string result) =>
            [.. Scores, new($"胜者：{Winner}，{result}", GameServerNoticeModes.ChatLine)];
    }

    private async ValueTask RefuseDicePickupAsync(SelectedSessionIdentity requester, DungeonRunId runId,
        PickupRollDisplay roll, GroundPickupStatus status, CancellationToken token)
    {
        var full = status is GroundPickupStatus.InventoryFull;
        var notices = roll.WithResult(full ? "背包已满，装备留在地面" : "装备未发放");
        var others = FindRecipients(requester, runId).Where(member => member != requester)
            .Select(member => new GameExplicitMessageTarget(member.ConnectionId, notices)).ToArray();
        var response = new GetItemResponse(false, full ? GetItemResponse.InventoryFull : (byte)0x01);
        await outbox.RegisterExplicitAsync(requester.ConnectionId,
            new GameExplicitMessageDelivery([response, .. notices], others), token).ConfigureAwait(false);
    }
}
