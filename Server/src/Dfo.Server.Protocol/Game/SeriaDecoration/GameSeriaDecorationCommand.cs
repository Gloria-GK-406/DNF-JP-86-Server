using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal sealed record GameSeriaDecorationCommand(NetworkDispatchContext Dispatch, SeriaDecorationRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameSeriaDecorationCommandHandler(ISelectedSessionDomainService sessions,
    ISeriaDecorationDomainService decoration, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock) : ICommandHandler<GameSeriaDecorationCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameSeriaDecorationCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        if (command.Input.Slot is not { } wireSlot
            || context.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || sessions.FindByConnection(connection) != selected.Recipient.Session)
            return await RejectAsync(connection, 1, ct).ConfigureAwait(false);

        BusinessSlot slot;
        try { slot = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, wireSlot)); }
        catch (InventorySlotMappingException) { return await RejectAsync(connection, 23, ct).ConfigureAwait(false); }

        var result = await units.WriteAsync(context, new("seria-decoration", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                unit.Footprint.DemandActive(selected.Recipient.Session);
                var result = await decoration.DecorateAsync(selected.Recipient.Session, slot, null, token).ConfigureAwait(false);
                if (result.Debit is not null) unit.Footprint.RecordInventorySlots(selected.Recipient.Session, [slot]);
                return result;
            }, ct).ConfigureAwait(false);
        if (result.Debit is null)
        {
            var error = result.Outcome switch
            {
                SeriaDecorationOutcome.Complete => (byte)20,
                SeriaDecorationOutcome.MissingMaterial => (byte)23,
                _ => (byte)1,
            };
            return await RejectAsync(connection, error, ct).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection, new SeriaDecorationResponse(0, wireSlot, checked((ushort)result.Stage)), ct).ConfigureAwait(false);
        await outbox.RegisterExplicitAsync(connection, new(SeriaDecorationProjection.Messages(result, clock.GetUtcNow()), []), ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<bool> RejectAsync(NetworkConnectionId connection, byte error, CancellationToken ct)
    {
        await outbox.RegisterCmdAsync(connection, new SeriaDecorationResponse(error), ct).ConfigureAwait(false);
        return false;
    }
}
