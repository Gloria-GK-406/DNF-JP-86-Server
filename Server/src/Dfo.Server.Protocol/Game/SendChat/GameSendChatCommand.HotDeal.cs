using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.HotDeal;

namespace Dfo.Server.Protocol.Game.SendChat;

internal sealed partial class GameSendChatCommandHandler
{
    private static bool IsHotDealLine(ReadOnlySpan<byte> text) =>
        text.SequenceEqual("!hotdeal"u8) || text.StartsWith("!hotdeal "u8);

    private async ValueTask<bool> HandleHotDealAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        SendChatRequest request, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(request.Metadata)) return false;
        var connection = recipient.Connection ?? throw new InvalidOperationException("Hot Deal chat requires a connection.");
        var session = recipient.Session;
        var parts = Encoding.ASCII.GetString(request.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!hotDeals.CanShop(session))
            return await TellAsync("请在城镇参加限时特卖。").ConfigureAwait(false);
        if (parts.Length == 1 || parts is [_, "tv"])
        {
            var lookup = await units.ReadOnlyAsync(execution, new("HotDealQuote", [recipient]),
                async token => new { Quote = await hotDeals.QuoteAsync(session.AccountId, clock.GetUtcNow(), token).ConfigureAwait(false) },
                ct).ConfigureAwait(false);
            var quote = lookup.Quote;
            if (quote is null) return await TellAsync("限时特卖当前没有开放货单。").ConfigureAwait(false);
            if (parts.Length == 2)
            {
                if (!hotDeals.CanUseNativePanel(session))
                    return await TellAsync("请在暗黑城广场打开特卖面板。").ConfigureAwait(false);
                await outbox.RegisterNotiAsync(connection.ConnectionId, new HotDealPanel(quote.Stock, quote.Remaining), ct)
                    .ConfigureAwait(false);
                return true;
            }
            await TellAsync(
                $"限时特卖 {quote.Name}×{quote.Quantity}，库存 {quote.Remaining}，截止 {quote.EndsAt:MM-dd HH:mm zzz}。")
                .ConfigureAwait(false);
            if (quote.BoughtToday) return await TellAsync("本账号今日已购。").ConfigureAwait(false);
            if (quote.Remaining == 0) return await TellAsync("本档已售罄。").ConfigureAwait(false);
            return await TellAsync(
                $"特惠之心 {quote.Hearts} 个：!hotdeal buy {quote.Code}；金币 {quote.Gold}：!hotdeal gold {quote.Code}")
                .ConfigureAwait(false);
        }
        if (parts is not [_, "buy" or "gold", { Length: 12 } code] || !code.All(Uri.IsHexDigit))
            return await TellAsync("输入 !hotdeal 查询货单和购买指令。").ConfigureAwait(false);

        var at = clock.GetUtcNow();
        var result = await HotDealPurchaseExecution.ExecuteAsync(units, execution, recipient, logger,
            token => hotDeals.PurchaseAsync(session, code, parts[1] == "gold", at, token), ct).ConfigureAwait(false);
        if (result.Status != HotDealStatus.Success)
            return await TellAsync(HotDealPurchaseExecution.ResultText(result.Status)).ConfigureAwait(false);

        var messages = HotDealPurchaseExecution.InventoryFrames(result, at);
        messages.Add(new GameServerNoticeMessage(HotDealPurchaseExecution.ResultText(result.Status), GameServerNoticeModes.ChatLine));
        await outbox.RegisterBatchAsync(connection, messages, ct).ConfigureAwait(false);
        return true;

        async ValueTask<bool> TellAsync(string text)
        {
            await outbox.RegisterNotiAsync(connection.ConnectionId,
                new GameServerNoticeMessage(text, GameServerNoticeModes.ChatLine), ct).ConfigureAwait(false);
            return true;
        }
    }
}
