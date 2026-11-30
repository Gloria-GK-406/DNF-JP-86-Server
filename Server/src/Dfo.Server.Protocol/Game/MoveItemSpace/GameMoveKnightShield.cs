using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.MoveItemSpace;

public sealed partial class GameMoveItemSpaceCommandHandler
{
    private static bool IsKnightShieldSpace(InventoryContainerType space) =>
        space is InventoryContainerType.KnightShieldCatalog or InventoryContainerType.KnightShieldEquipped;

    private async ValueTask<bool> MoveKnightShieldAsync(CommandExecutionContext execution,
        NetworkConnectionContext connection, MoveItemSpaceRequest message, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(message.Metadata)) return false;

        var source = message.SourceSlot;
        var destination = message.DestinationSlot;
        KnightShieldSlotEdit? edit = (source.Space, destination.Space) switch
        {
            (InventoryContainerType.KnightShieldCatalog, InventoryContainerType.KnightShieldEquipped) =>
                new KnightShieldSlotEdit.Equip(destination.Index, message.SourceInstanceValue),
            (InventoryContainerType.KnightShieldEquipped, InventoryContainerType.KnightShieldCatalog) =>
                new KnightShieldSlotEdit.Clear(source.Index),
            (InventoryContainerType.KnightShieldEquipped, InventoryContainerType.KnightShieldEquipped) =>
                new KnightShieldSlotEdit.Swap(source.Index, destination.Index),
            _ => null
        };

        if (!selectedSessions.TryGetInWorld(connection.ConnectionId, out var actor) || edit is null)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId,
                MoveItemSpaceResponse.Failure(source, destination, MoveItemSpaceResponse.NotMovable), ct).ConfigureAwait(false);
            return false;
        }

        var result = await units.WriteAsync(execution, new("MoveKnightShield", [new(actor, connection, message.Metadata)]),
            (_, token) => shieldDecks.EditAsync(actor, edit, token), ct).ConfigureAwait(false);
        if (result.Accepted)
        {
            await outbox.RegisterExplicitAsync(connection.ConnectionId, new GameExplicitMessageDelivery(
                [MoveItemSpaceResponse.Success(source, message.MoveCount, destination), new KnightShieldDeckMessage(result.Slots)],
                []), ct).ConfigureAwait(false);
        }
        else
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId,
                MoveItemSpaceResponse.Failure(source, destination, MoveItemSpaceResponse.NotMovable), ct).ConfigureAwait(false);
        }
        return result.Accepted;
    }
}
