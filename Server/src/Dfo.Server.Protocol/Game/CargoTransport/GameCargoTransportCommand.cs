using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.CargoTransport;

internal sealed record GameCargoTransportCommand(NetworkDispatchContext Dispatch, CargoTransportRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameCargoTransportCommandHandler(ISelectedSessionDomainService sessions,
    ICargoTransportStoneDomainService transfer, ICommandWorkUnits units, IGameCommandOutbox outbox,
    ICommandMessageOutbox messages, ILogger<GameCargoTransportCommandHandler> logger)
    : ICommandHandler<GameCargoTransportCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameCargoTransportCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection.ConnectionId;
        var session = sessions.FindByConnection(connection);
        var request = context.Request ?? throw new InvalidOperationException("Cargo transport requires an explicit request.");
        if (session is null || request is CommandRequestContext.ProtocolEffectRejected || !input.Valid)
            return await RejectAsync(CargoTransportRefusal.InvalidRequest).ConfigureAwait(false);
        if (request is not CommandRequestContext.ProtocolEffectSelected selected || selected.Recipient.Session != session)
            throw new InvalidOperationException("Cargo transport requires its originally selected actor.");

        BusinessSlot stone;
        BusinessSlot target;
        try
        {
            stone = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, input.StoneSlot));
            target = A21InventoryLayout.ToBusinessSlot(new(
                input.Mode == 1 ? InventoryContainerType.Pet : InventoryContainerType.Main, input.SourceSlot));
        }
        catch (InventorySlotMappingException)
        {
            return await RejectAsync(CargoTransportRefusal.InvalidRequest).ConfigureAwait(false);
        }
        if (input.Mode == 1 && target.Space != BusinessInventorySpace.CreatureInventory)
            return await RejectAsync(CargoTransportRefusal.InvalidRequest).ConfigureAwait(false);

        var outcome = await units.WriteResultAsync(context,
            new("cargo-transport-stone", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                try
                {
                    return new Settlement(await transfer.TransferAsync(session, stone, target, input.TargetRosterPosition,
                        unit.Footprint, token).ConfigureAwait(false), null);
                }
                catch (Exception cause) when (cause is CargoTransportRejectedException or ItemUsageRejectedException)
                {
                    unit.RequireRollback(cause);
                    return new Settlement(null, cause);
                }
            }, ct).ConfigureAwait(false);
        var settled = outcome switch
        {
            CommandWriteResult<Settlement>.Returned returned => returned.Value,
            CommandWriteResult<Settlement>.CommitRolledBack rollback => new Settlement(null, rollback.Cause),
            _ => throw new InvalidOperationException("Missing cargo transport settlement."),
        };
        if (settled.Receipt is not { } receipt)
        {
            if (settled.Error is CargoTransportRejectedException rejected)
                return await RejectAsync(rejected.Reason).ConfigureAwait(false);
            if (settled.Error is ItemUsageRejectedException)
                return await RejectAsync(CargoTransportRefusal.StoneUnavailable).ConfigureAwait(false);
            logger.LogError(settled.Error, "Cargo transfer failed for character {Character}", session.CharacterId);
            return await RejectAsync(CargoTransportRefusal.Unavailable).ConfigureAwait(false);
        }

        // The equipment ACK moves the currently visible source item into the cargo slot client-side.
        // Register it before authoritative updates that clear the source slot.
        await outbox.RegisterCmdAsync(connection, new CargoTransportResponse(0, input.StoneSlot, input.SourceSlot,
            checked((ushort)(receipt.RemainingStone?.Count ?? 0)), checked((ushort)receipt.DestinationIndex),
            input.Mode), ct).ConfigureAwait(false);
        var cleared = new List<GameSlot> { A21InventoryLayout.ToGameSlot(receipt.SourceSlot) };
        var updates = new List<CommittedInventoryUpdateState>();
        if (receipt.RemainingStone is { } remainder)
            updates.Add(Update(receipt.StoneSlot, remainder));
        else cleared.Add(A21InventoryLayout.ToGameSlot(receipt.StoneSlot));
        if (receipt.StoredEquipment is { } equipment)
            updates.Add(Update(new(BusinessInventorySpace.AccountCargo, receipt.DestinationIndex), equipment));

        foreach (var update in GameInventoryDelivery.Notifications(updates, [], cleared, receipt.SettledAt))
            await messages.RegisterAsync(connection, update, ct).ConfigureAwait(false);
        if (receipt.Pets is { } pets)
            await messages.RegisterAsync(connection, GameInstanceDelivery.Creatures(pets), ct).ConfigureAwait(false);
        return true;

        CommittedInventoryUpdateState Update(BusinessSlot slot, ItemSnapshot snapshot)
        {
            var wire = A21InventoryLayout.ToGameSlot(slot);
            return new(wire.Space, [new(snapshot.ItemUid, wire.Index, snapshot.ToCore())], receipt.SettledAt);
        }

        async ValueTask<bool> RejectAsync(CargoTransportRefusal reason)
        {
            logger.LogDebug("Cargo transport refused for {Character}: {Reason}", session?.CharacterId, reason);
            var error = reason switch
            {
                CargoTransportRefusal.CargoFull => 4,
                CargoTransportRefusal.TargetMissing => 17,
                CargoTransportRefusal.CargoDisabled => 19,
                CargoTransportRefusal.StoneUnavailable => 22,
                CargoTransportRefusal.TargetLocked => 214,
                _ => 7,
            };
            await outbox.RegisterCmdAsync(connection, new CargoTransportResponse((byte)error), ct).ConfigureAwait(false);
            return false;
        }
    }

    private sealed record Settlement(CargoTransportReceipt? Receipt, Exception? Error);
}
