using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.CardGame;

internal sealed record GameCardGameCommand(NetworkDispatchContext Dispatch, CardGameRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameCardGameCommandHandler(ISelectedSessionDomainService sessions, ICardGameDomainService cards,
    ICommandWorkUnits units, IGameCommandOutbox outbox, ILogger<GameCardGameCommandHandler> logger)
    : ICommandHandler<GameCardGameCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameCardGameCommand command, CancellationToken ct)
    {
        CardGameTurnReceipt? result = null;
        if (command.Input.Move is { } input && context.Request is CommandRequestContext.ProtocolEffectSelected selected
            && sessions.IsInWorld(selected.Recipient.Session))
        {
            var outcome = await units.WriteResultAsync(context,
                new("card-game", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
                async (unit, token) =>
                {
                    try
                    {
                        return new TurnSettlement(await cards.PlayAsync(selected.Recipient.Session, input, token), null);
                    }
                    catch (Exception failure) when (failure is not OperationCanceledException
                        && !TransactionOutcomeUncertainException.Contains(failure))
                    {
                        unit.RequireRollback(failure);
                        return new TurnSettlement(null, failure);
                    }
                }, ct);
            var settlement = outcome switch
            {
                CommandWriteResult<TurnSettlement>.Returned returned => returned.Value,
                CommandWriteResult<TurnSettlement>.CommitRolledBack rollback => new(null, rollback.Cause),
                _ => throw new InvalidOperationException("Card game returned no transaction result."),
            };
            if (settlement.Failure is { } failure)
                logger.LogError(failure, "Card game action did not settle for {Character}", selected.Recipient.Session.CharacterId);
            result = settlement.Receipt;
        }

        var connection = command.Dispatch.Connection;
        if (result is null)
            await outbox.RegisterCmdAsync(connection.ConnectionId, new CardGameReply(null), ct);
        else
            await outbox.RegisterBatchAsync(connection, [new CardGameReply(result.Turn), new CardGameStatusMessage(result.Status)], ct);
        return result is not null;
    }

    private sealed record TurnSettlement(CardGameTurnReceipt? Receipt, Exception? Failure);
}

internal sealed record GameCardGameCompoundCommand(NetworkDispatchContext Dispatch, CardGameCompoundRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameCardGameCompoundCommandHandler(ISelectedSessionDomainService sessions, ICardGameDomainService cards,
    ICommandWorkUnits units, IGameCommandOutbox outbox, ILogger<GameCardGameCompoundCommandHandler> logger)
    : ICommandHandler<GameCardGameCompoundCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameCardGameCompoundCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (command.Input.First is not { } first || command.Input.Second is not { } second
            || context.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || !sessions.IsInWorld(selected.Recipient.Session))
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new CardGameCompoundReply(null), ct);
            return false;
        }

        var outcome = await units.WriteResultAsync(context,
            new("card-game-compound", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                try
                {
                    return new Settlement(await cards.CompoundAsync(selected.Recipient.Session, first, second, unit.Footprint, token), null);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    return new Settlement(null, failure);
                }
            }, ct);
        var settlement = outcome switch
        {
            CommandWriteResult<Settlement>.Returned value => value.Value,
            CommandWriteResult<Settlement>.CommitRolledBack rollback => new Settlement(null, rollback.Cause),
            _ => throw new InvalidOperationException("Card game compound returned no transaction result."),
        };
        if (settlement.Receipt is not { } receipt)
        {
            var noRoom = settlement.Failure is ContainerAdditionException { Reason: ContainerAdditionFailure.NoRoom };
            if (!noRoom && settlement.Failure is { } failure)
                logger.LogError(failure, "Card game compound did not settle for {Character}", selected.Recipient.Session.CharacterId);
            await outbox.RegisterCmdAsync(connection.ConnectionId, new CardGameCompoundReply(null, noRoom ? (byte)0x04 : (byte)0x13), ct);
            return false;
        }

        var updated = new List<InventoryItemState>();
        var emptied = new List<GameSlot>();
        foreach (var change in receipt.Changes)
        {
            var slot = A21InventoryLayout.ToGameSlot(change.Slot);
            if (change.Core is { } item)
                updated.Add(new(item.ItemUid, slot.Index, item.ToCore()));
            else
                emptied.Add(slot);
        }

        var messages = new List<IGameServerMessage> { new CardGameCompoundReply(receipt) };
        messages.AddRange(GameInventoryDelivery.Notifications(
            [new(InventoryContainerType.Main, updated, receipt.At)], [], emptied, receipt.At));
        if (receipt.Status is { } status) messages.Add(new CardGameStatusMessage(status));
        await outbox.RegisterBatchAsync(connection, messages, ct);
        return true;
    }

    private sealed record Settlement(CardGameCompoundReceipt? Receipt, Exception? Failure);
}

internal sealed class CardGameHandler(ICommandBus commands)
    : ClientMessageHandler<CardGameRequest>, IProtocolCommandMessageHandler<GameCardGameCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, CardGameRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCardGameCommand(context, message), ct);
}

internal sealed class CardGameCompoundHandler(ICommandBus commands)
    : ClientMessageHandler<CardGameCompoundRequest>, IProtocolCommandMessageHandler<GameCardGameCompoundCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, CardGameCompoundRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCardGameCompoundCommand(context, message), ct);
}
