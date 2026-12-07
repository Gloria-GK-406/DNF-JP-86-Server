using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.HotDeal;

internal sealed class HotDealNativeQuotes
{
    private readonly ConditionalWeakTable<SelectedSessionIdentity, HotDealQuote> quotes = new();

    internal HotDealQuote? Get(SelectedSessionIdentity session) => quotes.TryGetValue(session, out var quote) ? quote : null;

    internal void Set(SelectedSessionIdentity session, HotDealQuote? quote)
    {
        if (quote is null) quotes.Remove(session);
        else quotes.AddOrUpdate(session, quote);
    }
}

internal sealed class GameHotDealCommandHandler(ISelectedSessionDomainService sessions, IHotDealDomainService hotDeals,
    HotDealNativeQuotes quotes, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock,
    ILogger<GameHotDealCommandHandler> logger) : ICommandHandler<GameHotDealCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameHotDealCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session)
            || GameRequestFreshness.IsStale(command.Input.Metadata)) return false;

        var at = clock.GetUtcNow();
        var recipient = new SelectedSessionRecipient(session, connection, command.Input.Metadata);
        var input = command.Input;
        List<IGameServerMessage> frames = [];
        if (input.Action == HotDealAction.Invalid)
        {
            frames.Add(new HotDealAck(HotDealPanelState.NoUpdate));
        }
        else if (!hotDeals.CanUseNativePanel(session))
        {
            quotes.Set(session, null);
            var quote = await ReadQuoteAsync().ConfigureAwait(false);
            frames.Add(ReadOnlyAck(quote));
            frames.Add(Notice("请在城镇通过活动日历参加限时特卖。"));
        }
        else if (input.Action == HotDealAction.Query)
        {
            var quote = await ReadQuoteAsync().ConfigureAwait(false);
            quotes.Set(session, quote);
            frames.Add(QuoteAck(quote));
            if (quote is null)
                frames.Add(Notice(HotDealPurchaseExecution.ResultText(HotDealStatus.Closed)));
            else if (quote is { BoughtToday: true, Remaining: > 0 })
                frames.Add(Notice(HotDealPurchaseExecution.ResultText(HotDealStatus.AlreadyBought)));
        }
        else if (MaterialSlot(input.HeartSlot) is not { } slot)
        {
            frames.Add(new HotDealAck(HotDealPanelState.NeedHearts));
        }
        else if (quotes.Get(session) is not { } displayed || displayed.EndsAt <= at)
        {
            var quote = await ReadQuoteAsync().ConfigureAwait(false);
            quotes.Set(session, quote);
            frames.Add(QuoteAck(quote));
            frames.Add(Notice(quote is null ? "限时特卖当前没有开放货单。" : "特卖货单已刷新，请确认商品后再购买。"));
        }
        else
        {
            var result = await HotDealPurchaseExecution.ExecuteAsync(units, execution, recipient, logger,
                token => hotDeals.PurchaseAsync(session, displayed.Code, false, at, token, slot), ct).ConfigureAwait(false);
            var quote = await ReadQuoteAsync().ConfigureAwait(false);
            if (result.Status is HotDealStatus.Closed or HotDealStatus.QuoteChanged) quotes.Set(session, quote);
            frames.Add(result.Status switch
            {
                HotDealStatus.InsufficientFunds => new HotDealAck(HotDealPanelState.NeedHearts),
                HotDealStatus.NotInTown => ReadOnlyAck(quote),
                _ => QuoteAck(quote),
            });
            frames.AddRange(HotDealPurchaseExecution.InventoryFrames(result, at));
            frames.Add(Notice(result.Status == HotDealStatus.QuoteChanged
                ? "特卖货单已刷新，请确认商品后再购买。" : HotDealPurchaseExecution.ResultText(result.Status)));
        }

        await outbox.RegisterBatchAsync(connection, frames, ct).ConfigureAwait(false);
        return true;

        async ValueTask<HotDealQuote?> ReadQuoteAsync()
        {
            var lookup = await units.ReadOnlyAsync(execution, new("HotDealNativeQuote", [recipient]),
                async token => new { Quote = await hotDeals.QuoteAsync(session.AccountId, at, token).ConfigureAwait(false) }, ct)
                .ConfigureAwait(false);
            return lookup.Quote;
        }
    }

    private static HotDealAck QuoteAck(HotDealQuote? quote) => new(quote switch
    {
        null => HotDealPanelState.NoUpdate,
        { Remaining: 0 } => HotDealPanelState.SoldOut,
        { BoughtToday: true } => HotDealPanelState.ReadOnly,
        _ => HotDealPanelState.Available,
    }, quote);

    private static HotDealAck ReadOnlyAck(HotDealQuote? quote) => quote is null
        ? new(HotDealPanelState.NoUpdate) : new(HotDealPanelState.ReadOnly, quote);

    private static GameServerNoticeMessage Notice(string text) => new(text, GameServerNoticeModes.ChatLine);

    private static BusinessSlot? MaterialSlot(int wireSlot)
    {
        try
        {
            var slot = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, wireSlot));
            return slot.Space.IsCarriedItemSpace() ? slot : null;
        }
        catch (InventorySlotMappingException) { return null; }
    }
}
