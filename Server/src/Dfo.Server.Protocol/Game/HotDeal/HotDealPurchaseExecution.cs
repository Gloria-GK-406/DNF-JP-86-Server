using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.HotDeal;

internal static class HotDealPurchaseExecution
{
    internal static async ValueTask<HotDealPurchase> ExecuteAsync(ICommandWorkUnits units, CommandExecutionContext execution,
        SelectedSessionRecipient recipient, ILogger logger, Func<CancellationToken, ValueTask<HotDealPurchase>> purchase, CancellationToken ct)
    {
        var outcome = await units.WriteResultAsync(execution, new("HotDealPurchase", [recipient], Footprint: CommandFootprintMode.NonRequest),
            async (unit, token) =>
            {
                try { return await purchase(token).ConfigureAwait(false); }
                catch (HotDealPaymentException failure)
                {
                    unit.RequireRollback(failure);
                    return HotDealPurchase.Refused(HotDealStatus.InsufficientFunds);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    return LogFailure(failure);
                }
            }, ct).ConfigureAwait(false);

        return outcome switch
        {
            CommandWriteResult<HotDealPurchase>.Returned returned => returned.Value,
            CommandWriteResult<HotDealPurchase>.CommitRolledBack { Cause: HotDealPaymentException } =>
                HotDealPurchase.Refused(HotDealStatus.InsufficientFunds),
            CommandWriteResult<HotDealPurchase>.CommitRolledBack rollback => LogFailure(rollback.Cause),
            _ => throw new InvalidOperationException("Hot Deal purchase returned no outcome."),
        };

        HotDealPurchase LogFailure(Exception error)
        {
            logger.LogError(error, "Hot Deal purchase rolled back for {CharacterId}", recipient.Session.CharacterId);
            return HotDealPurchase.Refused(HotDealStatus.Failed);
        }
    }

    internal static List<IGameServerMessage> InventoryFrames(HotDealPurchase purchase, DateTimeOffset at)
    {
        List<IGameServerMessage> frames = [];
        foreach (var debit in purchase.Debits)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space,
                    [new InventoryItemState(null, slot.Index, remaining)], at))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
        }
        if (purchase.GoldBalance is { } gold) frames.Add(GameInventoryDelivery.CarriedGoldNotification(gold, at));
        return frames;
    }

    internal static string ResultText(HotDealStatus status) => status switch
    {
        HotDealStatus.Success => "限时特卖购买成功，请领取系统邮件附件。",
        HotDealStatus.NotInTown => "请在城镇参加限时特卖。",
        HotDealStatus.Closed => "限时特卖当前没有开放货单。",
        HotDealStatus.QuoteChanged => "报价已变化，请输入 !hotdeal 重新查询。",
        HotDealStatus.AlreadyBought => "本账号今日已购。",
        HotDealStatus.SoldOut => "本档已售罄。",
        HotDealStatus.InsufficientFunds => "所选支付方式余额不足。",
        _ => "购买未完成，请稍后重新查询。",
    };
}
