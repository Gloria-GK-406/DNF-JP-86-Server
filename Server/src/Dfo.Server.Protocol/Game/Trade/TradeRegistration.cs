using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.Trade;

public sealed record SetTradeStateRequest(GameMessageMetadata Metadata, byte State, bool Valid) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSetTradeState;
}

internal sealed class SetTradeStateDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length is 1 or 4 or 8 && body[0] <= 5 && body[1..].IndexOfAnyExcept((byte)0) < 0
            ? new SetTradeStateRequest(metadata, body[0], true) : new SetTradeStateRequest(metadata, 0, false);
}

public sealed record GameSetTradeStateCommand(NetworkDispatchContext Dispatch, SetTradeStateRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class SetTradeStateHandler(ICommandBus commands)
    : ClientMessageHandler<SetTradeStateRequest>, IProtocolCommandMessageHandler<GameSetTradeStateCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SetTradeStateRequest message, CancellationToken ct) =>
        await commands.SendAsync(new GameSetTradeStateCommand(context, message), ct).ConfigureAwait(false);
}

/// <summary>Closes the trades that stopped being usable and tells their sides.</summary>
/// <remarks>
/// What stops a trade here is its own business: an invitation unanswered for a minute, or a side that moved to another
/// area or left town (<see cref="IPlayerTradeDomainService.Invalidate"/> when it moved). A side whose session left
/// had its trade closed in the departure; a trade still found here with a side out of the world is one whose departure
/// step failed.
/// </remarks>
internal sealed class TradeExpiryTask(IPlayerTradeDomainService trades, ISelectedSessionDomainService sessions,
    IGameCommandOutbox outbox, ICharacterInventoryEntryDomainService inventories,
    IAccountInventoryEntryDomainService accounts, TimeProvider clock) : IScheduledGameplayTask
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var trade in trades.InvalidTrades())
            if (trades.Close(trade))
                await TradeProjection.SendClosureAsync(sessions, outbox, inventories, accounts, clock, trade, false, ct)
                    .ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}

internal static class TradeRegistration
{
    internal static void AddPlayerTradeSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<SetTradeStateDecoder>(ClientMessageType.GameSetTradeState);
        services.AddGameCmdMessageEncoder<TradePeerReply, TradePeerReplyEncoder>();
        services.AddGameNotiMessageEncoder<TradeNotice, TradeNoticeEncoder>();
        services.AddProtocolCommandHandler<GameSetTradeStateCommand, bool, GameSetTradeStateCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSetTradeState, typeof(SetTradeStateRequest)));
        services.RegisterProtocolMessageHandler<SetTradeStateHandler, SetTradeStateRequest, GameSetTradeStateCommand>(
            ClientMessageType.GameSetTradeState, typeof(SetTradeStateRequest));
        services.AddSessionDepartureNoticeProjection<PlayerTradeDepartureNotice, PlayerTradeDepartureNoticeProjection>();
        services.AddScoped<TradeExpiryTask>();
        services.AddScheduledTask(new("player-trade.expiry", new IntervalTaskSchedule(TimeSpan.FromSeconds(1)),
            typeof(TradeExpiryTask)));
    }
}
