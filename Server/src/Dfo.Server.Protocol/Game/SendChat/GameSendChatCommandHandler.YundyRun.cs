using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Protocol.Game.SendChat;

internal sealed partial class GameSendChatCommandHandler
{
    private async ValueTask<bool> ExchangeYundyRunRewardAsync(CommandExecutionContext execution, GameSendChatCommand command,
        int offer, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;
        var actor = new SelectedSessionRecipient(session, command.Dispatch.Connection, command.Input.Metadata);
        var result = await units.WriteAsync(execution, new("yundy-run.exchange", [actor], Footprint: CommandFootprintMode.NonRequest),
            async (unit, token) =>
            {
                try { return await yundyRun.ExchangeAsync(session, offer, unit.Footprint, token).ConfigureAwait(false); }
                catch (NpcShopPurchaseRejectedException refused)
                {
                    unit.RequireRollback();
                    return NpcShopPurchaseResult.Refused(refused.Reason);
                }
            }, ct).ConfigureAwait(false);
        IReadOnlyList<IGameServerMessage> messages = result.Receipt is { } receipt
            ? [.. NpcShopInventoryProjection.SpentItems(receipt), .. NpcShopInventoryProjection.GrantedItems(receipt),
                new GameServerNoticeMessage($"勇士酷跑：已兑换道具 {receipt.ItemId}。", GameServerNoticeModes.ChatLine)]
            : [new GameServerNoticeMessage(result.Rejection switch
            {
                NpcShopRejection.InsufficientMaterials => "勇士酷跑：背包里的碎片不足。",
                NpcShopRejection.PurchaseLimitReached => "勇士酷跑：此道具已达兑换上限。",
                NpcShopRejection.NoRoom => "勇士酷跑：背包空间不足。",
                _ => "勇士酷跑：请在活动开放期间到赛丽亚房间兑换。",
            }, GameServerNoticeModes.ChatLine)];
        await outbox.RegisterExplicitAsync(session.ConnectionId, new(messages, []), ct).ConfigureAwait(false);
        return result.Receipt is not null;
    }
}
