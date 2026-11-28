using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.EmblemOperations;

internal sealed record GameEmblemOperationCommand(NetworkDispatchContext Dispatch, EmblemOperationRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameEmblemOperationCommandHandler(ISelectedSessionDomainService sessions,
    IEmblemOperationDomainService emblems, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock, ILogger<GameEmblemOperationCommandHandler> logger) : ICommandHandler<GameEmblemOperationCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameEmblemOperationCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var message = command.Input;
        var isCompound = message.MessageType == ClientMessageType.GameCompoundEmblem;
        if (message is { Materials: null, Collection: null }
            || context.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || !sessions.IsInWorld(selected.Recipient.Session))
            return await RefuseAsync(EmblemOperationRejection.Invalid).ConfigureAwait(false);

        var outcome = await units.WriteResultAsync(context,
            new("emblem-operation", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                try
                {
                    var session = selected.Recipient.Session;
                    var result = message.Materials is { } materials
                        ? await emblems.CompoundAsync(session, materials, unit.Footprint, token).ConfigureAwait(false)
                        : await emblems.CollectAsync(session, message.Collection!, unit.Footprint, token).ConfigureAwait(false);
                    return new Settlement(result, null);
                }
                catch (Exception failure) when (failure is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(failure))
                {
                    unit.RequireRollback(failure);
                    return new Settlement(null, failure);
                }
            }, ct).ConfigureAwait(false);

        var settlement = outcome switch
        {
            CommandWriteResult<Settlement>.Returned returned => returned.Value,
            CommandWriteResult<Settlement>.CommitRolledBack rollback => new Settlement(null, rollback.Cause),
            _ => throw new InvalidOperationException("Emblem operation returned no outcome."),
        };
        if (settlement.Failure is ContainerAdditionException { Reason: ContainerAdditionFailure.NoRoom })
            return await RefuseAsync(EmblemOperationRejection.NoRoom).ConfigureAwait(false);
        if (settlement.Failure is { } error)
            logger.LogError(error, "Emblem operation failed for {CharacterId}", selected.Recipient.Session.CharacterId);
        if (settlement.Result?.Receipt is not { } receipt)
            return await RefuseAsync(settlement.Result?.Rejection ?? EmblemOperationRejection.Invalid).ConfigureAwait(false);

        var reply = new EmblemOperationReply(isCompound ? ServerMessageType.GameCompoundEmblem
            : ServerMessageType.GameCollectEmblem, receipt.ItemId, receipt.Count);
        await outbox.RegisterBatchAsync(connection, SuccessMessages(reply, receipt, clock.GetUtcNow()), ct).ConfigureAwait(false);
        return true;

        async ValueTask<bool> RefuseAsync(EmblemOperationRejection rejection)
        {
            if (isCompound)
            {
                await outbox.RegisterCmdAsync(connection.ConnectionId, new EmblemOperationReply(
                    ServerMessageType.GameCompoundEmblem, Reason: rejection == EmblemOperationRejection.NoRoom ? (byte)0x17 : (byte)0x16),
                    ct).ConfigureAwait(false);
                return false;
            }

            var status = rejection switch
            {
                EmblemOperationRejection.DifferentGrades => 2u,
                EmblemOperationRejection.EmptySockets => 4u,
                _ => 1u,
            };
            await outbox.RegisterBatchAsync(connection,
                [new EmblemOperationReply(ServerMessageType.GameCollectEmblem, Status: status),
                 new EmblemOperationReply(ServerMessageType.GameCollectEmblem, ItemId: -1)], ct).ConfigureAwait(false);
            return false;
        }
    }

    private static IReadOnlyList<IGameServerMessage> SuccessMessages(EmblemOperationReply reply,
        EmblemOperationReceipt receipt, DateTimeOffset at)
    {
        var slots = receipt.Changes.Select(change => (Change: change, Slot: A21InventoryLayout.ToGameSlot(change.Slot))).ToArray();
        var updates = slots.Where(entry => entry.Change.Item is not null).GroupBy(entry => entry.Slot.Space)
            .Select(group => new CommittedInventoryUpdateState(group.Key,
                group.Select(entry => new InventoryItemState(entry.Change.Item!.ItemUid, entry.Slot.Index,
                    entry.Change.Item.ToCore())).ToArray(), at)).ToArray();
        return [reply, .. GameInventoryDelivery.Notifications(updates,
            slots.Where(entry => entry.Change.ReplacesConsumedSlot).Select(entry => entry.Slot),
            slots.Where(entry => entry.Change.Item is null).Select(entry => entry.Slot), at)];
    }

    private sealed record Settlement(EmblemOperationResult? Result, Exception? Failure);
}
