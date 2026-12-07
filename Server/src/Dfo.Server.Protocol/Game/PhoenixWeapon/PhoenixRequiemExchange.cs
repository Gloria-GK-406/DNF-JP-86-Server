using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal sealed record PhoenixRequiemRequest(GameMessageMetadata Metadata, short WeaponSlot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GamePhoenixRequiemExchange;
}

internal sealed class PhoenixRequiemDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 18) return null;
        var weapon = BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
        return weapon is >= 0 and <= short.MaxValue ? new PhoenixRequiemRequest(metadata, (short)weapon) : null;
    }
}

internal sealed record PhoenixRequiemAck(bool Succeeded) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GamePhoenixRequiemExchange;
}

internal sealed class PhoenixRequiemAckEncoder : GameCmdMessageEncoder<PhoenixRequiemAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PhoenixRequiemAck message)
    {
        Span<byte> status = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(status, message.Succeeded ? 0 : 2);
        return OnePayload(message, GameCmdEnvelope.Accept(status));
    }
}

internal sealed record PhoenixRequiemCommand(NetworkDispatchContext Dispatch, PhoenixRequiemRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class PhoenixRequiemHandler(ICommandBus commands)
    : ClientMessageHandler<PhoenixRequiemRequest>, IProtocolCommandMessageHandler<PhoenixRequiemCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PhoenixRequiemRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new PhoenixRequiemCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class PhoenixRequiemCommandHandler(ISelectedSessionDomainService sessions,
    IPhoenixWeaponDomainService activity, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<PhoenixRequiemCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, PhoenixRequiemCommand command,
        CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort) return false;

        var at = clock.GetUtcNow();
        var exchanged = PhoenixWeaponSlots.TryMain(input.WeaponSlot, out var weapon)
            && await units.WriteAsync(execution, new("PhoenixRequiem", [new(session, connection, input.Metadata)]),
                (_, token) => activity.ExchangeRequiemAsync(session, weapon, at, token), ct).ConfigureAwait(false);
        List<IGameServerMessage> messages = [new PhoenixRequiemAck(exchanged)];
        if (exchanged)
            messages.Add(GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, input.WeaponSlot, at));
        await outbox.RegisterSessionExplicitAsync(session, new(messages, []), ct).ConfigureAwait(false);
        return exchanged;
    }
}
