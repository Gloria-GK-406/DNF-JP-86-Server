using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Commands;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.YundyRunActivity;

/// <summary>Yundy Run's chat entry and reward exchange. Both check the speaker's session themselves, ahead of the chat checks.</summary>
internal sealed class YundyRunChat(ISelectedSessionDomainService sessions, IYundyRunDomainService yundyRun,
    DungeonEntryCoordinator dungeonEntry, ICommandWorkUnits units, IGameCommandOutbox outbox) : IChatCommandParticipant
{
    public string Command => "!yundyrun";
    public ChatCommandStage Stage => ChatCommandStage.BeforeChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct)
    {
        var text = line.Request.Text;
        if (text.AsSpan().SequenceEqual("!yundyrun"u8))
            return await dungeonEntry.EnterYundyRunFromTownAsync(line.Execution, line.Dispatch, line.Request.Metadata, ct)
                .ConfigureAwait(false);
        var prefix = "!yundyrun exchange "u8;
        if (text.Length == prefix.Length + 1 && text.AsSpan().StartsWith(prefix) && text[^1] is >= (byte)'1' and <= (byte)'5')
            return await ExchangeAsync(line.Execution, line.Dispatch, line.Request, text[^1] - '0', ct).ConfigureAwait(false);
        return null;
    }

    private async ValueTask<bool> ExchangeAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        SendChatRequest request, int offer, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(request.Metadata)
            || sessions.FindByConnection(dispatch.Connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;
        var actor = new SelectedSessionRecipient(session, dispatch.Connection, request.Metadata);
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
