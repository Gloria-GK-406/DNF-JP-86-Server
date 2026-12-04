using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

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
        if (parts.Length == 1)
        {
            var lookup = await units.ReadOnlyAsync(execution, new("HotDealQuote", [recipient]),
                async token => new { Quote = await hotDeals.QuoteAsync(session.AccountId, clock.GetUtcNow(), token).ConfigureAwait(false) },
                ct).ConfigureAwait(false);
            var quote = lookup.Quote;
            if (quote is null) return await TellAsync("限时特卖当前没有开放货单。").ConfigureAwait(false);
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
        var outcome = await units.WriteResultAsync(execution, new("HotDealPurchase", [recipient], Footprint: CommandFootprintMode.NonRequest),
            async (unit, token) =>
            {
                try
                {
                    return await hotDeals.PurchaseAsync(session, code, parts[1] == "gold", at, token).ConfigureAwait(false);
                }
                catch (HotDealPaymentException failure)
                {
                    unit.RequireRollback(failure);
                    return HotDealPurchase.Refused(HotDealStatus.InsufficientFunds);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    logger.LogError(failure, "Hot Deal purchase rolled back for {CharacterId}", session.CharacterId);
                    unit.RequireRollback(failure);
                    return HotDealPurchase.Refused(HotDealStatus.Failed);
                }
            }, ct).ConfigureAwait(false);

        var result = outcome switch
        {
            CommandWriteResult<HotDealPurchase>.Returned returned => returned.Value,
            CommandWriteResult<HotDealPurchase>.CommitRolledBack { Cause: HotDealPaymentException } =>
                HotDealPurchase.Refused(HotDealStatus.InsufficientFunds),
            CommandWriteResult<HotDealPurchase>.CommitRolledBack rollback => FailedCommit(rollback.Cause),
            _ => throw new InvalidOperationException("Hot Deal purchase returned no outcome."),
        };
        if (result.Status == HotDealStatus.Success)
        {
            List<IGameServerMessage> messages = [.. result.Debits.Select(debit => SlotState(debit, at))];
            if (result.GoldBalance is { } gold) messages.Add(GameInventoryDelivery.CarriedGoldNotification(gold, at));
            messages.Add(new GameServerNoticeMessage("限时特卖购买成功，请领取系统邮件附件。", GameServerNoticeModes.ChatLine));
            await outbox.RegisterBatchAsync(connection, messages, ct).ConfigureAwait(false);
            return true;
        }
        return await TellAsync(result.Status switch
        {
            HotDealStatus.NotInTown => "请在城镇参加限时特卖。",
            HotDealStatus.Closed => "限时特卖当前没有开放货单。",
            HotDealStatus.QuoteChanged => "报价已变化，请输入 !hotdeal 重新查询。",
            HotDealStatus.AlreadyBought => "本账号今日已购。",
            HotDealStatus.SoldOut => "本档已售罄。",
            HotDealStatus.InsufficientFunds => "所选支付方式余额不足。",
            _ => "购买未完成，请稍后重新查询。",
        }).ConfigureAwait(false);

        HotDealPurchase FailedCommit(Exception failure)
        {
            logger.LogError(failure, "Hot Deal purchase commit rolled back for {CharacterId}", session.CharacterId);
            return HotDealPurchase.Refused(HotDealStatus.Failed);
        }

        async ValueTask<bool> TellAsync(string text)
        {
            await outbox.RegisterNotiAsync(connection.ConnectionId,
                new GameServerNoticeMessage(text, GameServerNoticeModes.ChatLine), ct).ConfigureAwait(false);
            return true;
        }
    }
}
