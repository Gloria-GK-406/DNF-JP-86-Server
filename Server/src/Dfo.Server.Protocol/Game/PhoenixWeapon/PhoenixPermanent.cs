using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal sealed record PhoenixPermanentRequest(GameMessageMetadata Metadata, short WeaponSlot, short VoucherSlot)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GamePhoenixPermanent;
}

internal sealed class PhoenixPermanentDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 22) return null;
        var weapon = BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
        var voucher = BinaryPrimitives.ReadInt32LittleEndian(body[18..]);
        return weapon is >= 0 and <= short.MaxValue && voucher is >= 0 and <= short.MaxValue
            ? new PhoenixPermanentRequest(metadata, (short)weapon, (short)voucher) : null;
    }
}

internal sealed record PhoenixPermanentAck(bool Succeeded) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GamePhoenixPermanent;
}

internal sealed class PhoenixPermanentAckEncoder : GameCmdMessageEncoder<PhoenixPermanentAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PhoenixPermanentAck message)
    {
        Span<byte> status = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(status, message.Succeeded ? 0 : 2);
        return OnePayload(message, GameCmdEnvelope.Accept(status));
    }
}

internal sealed record PhoenixPermanentCommand(NetworkDispatchContext Dispatch, PhoenixPermanentRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class PhoenixPermanentHandler(ICommandBus commands)
    : ClientMessageHandler<PhoenixPermanentRequest>, IProtocolCommandMessageHandler<PhoenixPermanentCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        PhoenixPermanentRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new PhoenixPermanentCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class PhoenixPermanentCommandHandler(ISelectedSessionDomainService sessions,
    IPhoenixWeaponDomainService activity, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<PhoenixPermanentCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, PhoenixPermanentCommand command,
        CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort) return false;

        var at = clock.GetUtcNow();
        PhoenixPermanentResult? result = null;
        if (PhoenixWeaponSlots.TryMain(input.WeaponSlot, out var weapon) && PhoenixWeaponSlots.TryMain(input.VoucherSlot, out var voucher))
            result = await units.WriteAsync(execution, new("PhoenixPermanent", [new(session, connection, input.Metadata)]),
                (_, token) => activity.RedeemPermanentAsync(session, weapon, voucher, at, token), ct).ConfigureAwait(false);

        List<IGameServerMessage> messages = [new PhoenixPermanentAck(result?.Weapon is not null)];
        if (result is { Weapon: { } permanent })
        {
            messages.Add(GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, input.WeaponSlot, at));
            if (result.RemainingVoucher is null)
                messages.Add(GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, input.VoucherSlot, at));
            List<InventoryItemState> changed = [new(null, input.WeaponSlot, permanent.ToCore())];
            if (result.RemainingVoucher is { } remaining)
                changed.Add(new(null, input.VoucherSlot, remaining.ToCore()));
            messages.Add(GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(InventoryContainerType.Main, changed, at)));
        }
        await outbox.RegisterSessionExplicitAsync(session, new(messages, []), ct).ConfigureAwait(false);
        return result?.Weapon is not null;
    }
}

internal static class PhoenixWeaponSlots
{
    internal static bool TryMain(short index, out BusinessSlot slot)
    {
        try
        {
            slot = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, index));
            return true;
        }
        catch (InventorySlotMappingException)
        {
            slot = default;
            return false;
        }
    }
}
