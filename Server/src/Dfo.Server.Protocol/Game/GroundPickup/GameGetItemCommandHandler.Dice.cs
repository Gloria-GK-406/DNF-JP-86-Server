using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.GroundPickup;

internal sealed partial class GameGetItemCommandHandler
{
    private async ValueTask<string> PreparePickupRollAsync(GroundPickupDice dice, CharacterId winner,
        CancellationToken token)
    {
        var itemName = await items.ItemNameAsync(dice.ItemId, token).ConfigureAwait(false)
            ?? dice.ItemId.ToString(CultureInfo.InvariantCulture);
        var names = await identities.ReadAsync(dice.Rounds[0].Select(score => score.CharacterId).ToArray(), token)
            .ConfigureAwait(false);

        string Name(CharacterId id) => names.TryGetValue(id, out var identity)
            ? Encoding.UTF8.GetString(identity.Name)
            : id.Value.ToString(CultureInfo.InvariantCulture);

        var rounds = dice.Rounds.Select(round => string.Join(' ', round.Select(score =>
            $"{Name(score.CharacterId)}:{score.Points.ToString(CultureInfo.InvariantCulture)}点")));
        return $"[Roll] [{itemName}] {string.Join(" | 加掷 ", rounds)} | 最高点：{Name(winner)}";
    }

    private static GameServerNoticeMessage DiceNotice(string rollText, string result) =>
        new($"{rollText}，{result}", GameServerNoticeModes.ChatLine);

    private async ValueTask RefuseDicePickupAsync(SelectedSessionIdentity requester, DungeonRunId runId,
        string rollText, GroundPickupStatus status, CancellationToken token)
    {
        var full = status is GroundPickupStatus.InventoryFull;
        var notice = DiceNotice(rollText, full ? "背包已满，装备留在地面" : "装备未发放");
        var others = FindRecipients(requester, runId).Where(member => member != requester)
            .Select(member => new GameExplicitMessageTarget(member.ConnectionId, [notice])).ToArray();
        await outbox.RegisterExplicitAsync(requester.ConnectionId,
            new GameExplicitMessageDelivery([new GetItemResponse(false, full ? GetItemResponse.InventoryFull : (byte)0x01), notice], others),
            token).ConfigureAwait(false);
    }
}
