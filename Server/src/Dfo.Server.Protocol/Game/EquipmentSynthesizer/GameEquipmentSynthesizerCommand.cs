using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.EquipmentSynthesizer;

public sealed record GameEquipmentSynthesizerCommand(NetworkDispatchContext Dispatch, EquipmentSynthesizerRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameEquipmentSynthesizerCommandHandler(IEquipmentSynthesizerDomainService synthesizer,
    ICommandWorkUnits units, IGameCommandOutbox outbox, ILogger<GameEquipmentSynthesizerCommandHandler> logger)
    : ICommandHandler<GameEquipmentSynthesizerCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameEquipmentSynthesizerCommand command,
        CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var request = command.Input;
        if (!request.Valid || context.Request is not CommandRequestContext.ProtocolEffectSelected selected)
            return await RefuseAsync().ConfigureAwait(false);

        EquipmentSynthesizerInput input;
        try
        {
            input = new(OpeningWireSlots.FromMain(request.SynthesizerSlot), OpeningWireSlots.FromMain(request.FirstSlot),
                OpeningWireSlots.FromMain(request.SecondSlot), request.Mode);
        }
        catch (OpeningRejectedException) { return await RefuseAsync().ConfigureAwait(false); }

        var outcome = await units.WriteResultAsync(context,
            new("equipment-synthesizer", [selected.Recipient], CommandWorkUnitKind.MainSettlement), async (unit, token) =>
            {
                try
                {
                    return new Settlement(await synthesizer.CompoundAsync(selected.Recipient.Session, input, unit.Footprint, token)
                        .ConfigureAwait(false), null);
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
            _ => throw new InvalidOperationException("Missing synthesizer settlement."),
        };
        if (settlement.Receipt is not { } receipt)
        {
            if (settlement.Failure is OpeningRejectedException rejected)
            {
                logger.LogDebug("Equipment synthesis refused for {Character}: {Reason}", selected.Recipient.Session.CharacterId, rejected.Message);
                return await RefuseAsync(rejected.Reason == OpeningRejection.MissingMaterial ? (byte)0x16 : (byte)0x11)
                    .ConfigureAwait(false);
            }
            logger.LogError(settlement.Failure, "Equipment synthesis failed for {Character}", selected.Recipient.Session.CharacterId);
            return await RefuseAsync().ConfigureAwait(false);
        }

        var updates = new List<InventoryItemState>();
        var cleared = new List<GameSlot>();
        foreach (var change in receipt.Changes)
        {
            var slot = A21InventoryLayout.ToGameSlot(change.Slot);
            if (change.Core is { } item) updates.Add(new(item.ItemUid, slot.Index, item.ToCore()));
            else cleared.Add(slot);
        }

        // A21 first consumes the relative deltas and constructs the result object locally.
        await outbox.RegisterBatchAsync(connection,
            [new EquipmentSynthesizerResponse(0, request, receipt), .. GameInventoryDelivery.Notifications(
                [new(InventoryContainerType.Main, updates, receipt.SettledAt)], [], cleared, receipt.SettledAt)], ct).ConfigureAwait(false);
        return true;

        async ValueTask<bool> RefuseAsync(byte error = 0x11)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new EquipmentSynthesizerResponse(error), ct).ConfigureAwait(false);
            return false;
        }
    }

    private sealed record Settlement(EquipmentSynthesizerReceipt? Receipt, Exception? Failure);
}
