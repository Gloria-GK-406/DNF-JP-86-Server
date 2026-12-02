using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.EquipmentLocks;

internal sealed record EquipmentLockRequest(GameMessageMetadata Metadata, GameSlot Slot, EquipmentLockAction Action)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => (ClientMessageType)(0x0001_0000 | TypeOf(Action));

    internal static ushort TypeOf(EquipmentLockAction action) => action switch
    {
        EquipmentLockAction.Lock => GameProtocol.EquipmentLockType,
        EquipmentLockAction.RequestUnlock => GameProtocol.EquipmentUnlockType,
        EquipmentLockAction.CancelUnlock => GameProtocol.EquipmentUnlockCancelType,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };
}

internal abstract class EquipmentLockDecoder(EquipmentLockAction action) : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 3)
            throw new InvalidDataException($"Equipment lock command requires 3 body bytes; received {body.Length}.");
        return new EquipmentLockRequest(metadata,
            new((InventoryContainerType)body[0], BinaryPrimitives.ReadUInt16LittleEndian(body[1..])), action);
    }
}

internal sealed class LockEquipmentDecoder() : EquipmentLockDecoder(EquipmentLockAction.Lock);
internal sealed class RequestEquipmentUnlockDecoder() : EquipmentLockDecoder(EquipmentLockAction.RequestUnlock);
internal sealed class CancelEquipmentUnlockDecoder() : EquipmentLockDecoder(EquipmentLockAction.CancelUnlock);

internal sealed record EquipmentLockReply(EquipmentLockRequest Request, EquipmentLockResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => (ServerMessageType)Request.MessageType;
}

internal sealed class EquipmentLockReplyEncoder : GameCmdMessageEncoder<EquipmentLockReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EquipmentLockReply message) =>
        OnePayload(EquipmentLockRequest.TypeOf(message.Request.Action), EncodeBody(message));

    internal static byte[] EncodeBody(EquipmentLockReply message)
    {
        var hasTimer = message.Request.Action == EquipmentLockAction.RequestUnlock;
        var code = message.Result.Refusal switch
        {
            EquipmentLockRefusal.None => (byte)0,
            EquipmentLockRefusal.EmptySlot => (byte)0x15,
            EquipmentLockRefusal.NoLockId => (byte)0x16,
            _ => (byte)0x13,
        };
        if (code != 0)
            return hasTimer ? [0, code, 0, 0, 0, 0] : [0, code];

        var body = new byte[hasTimer ? 8 : 4];
        body[0] = 1;
        WriteSlot(body.AsSpan(1), message.Request.Slot);
        if (hasTimer)
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Result.RemainingSeconds);
        return body;
    }

    internal static void WriteSlot(Span<byte> body, GameSlot slot)
    {
        body[0] = (byte)slot.Space;
        BinaryPrimitives.WriteUInt16LittleEndian(body[1..], checked((ushort)slot.Index));
    }
}

internal sealed record GameEquipmentLockCommand(NetworkDispatchContext Dispatch, EquipmentLockRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameEquipmentLockCommandHandler(ISelectedSessionDomainService sessions,
    IEquipmentLockDomainService locks, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameEquipmentLockCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameEquipmentLockCommand command,
        CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)) return false;
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var actor)) return false;

        var result = new EquipmentLockResult(EquipmentLockRefusal.InvalidState);
        if (TryMap(input.Slot) is { } slot)
        {
            result = await units.WriteAsync(context, new("inventory.equipment-lock", [new(actor, connection, input.Metadata)]),
                (_, token) => locks.ChangeAsync(actor.CharacterId, slot, input.Action, token), ct).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection.ConnectionId, new EquipmentLockReply(input, result), ct).ConfigureAwait(false);
        return result.Refusal == EquipmentLockRefusal.None;
    }

    private static BusinessSlot? TryMap(GameSlot slot)
    {
        try { return A21InventoryLayout.ToBusinessSlot(slot); }
        catch (InventorySlotMappingException) { return null; }
    }
}

internal sealed class EquipmentLockHandler(ICommandBus commands)
    : ClientMessageHandler<EquipmentLockRequest>, IProtocolCommandMessageHandler<GameEquipmentLockCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, EquipmentLockRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameEquipmentLockCommand(context, message), ct).ConfigureAwait(false);
}

internal static class EquipmentLockRegistration
{
    internal static void AddEquipmentLockSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<EquipmentLockEntryParticipant>();
        services.AddGameCmdMessageDecoder<LockEquipmentDecoder>(ClientMessageType.GameEquipmentLock);
        services.AddGameCmdMessageDecoder<RequestEquipmentUnlockDecoder>(ClientMessageType.GameEquipmentUnlock);
        services.AddGameCmdMessageDecoder<CancelEquipmentUnlockDecoder>(ClientMessageType.GameEquipmentUnlockCancel);
        services.AddGameCmdMessageEncoder<EquipmentLockReply, EquipmentLockReplyEncoder>();
        services.AddProtocolCommandHandler<GameEquipmentLockCommand, bool, GameEquipmentLockCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameEquipmentLock, typeof(EquipmentLockRequest)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameEquipmentUnlock, typeof(EquipmentLockRequest)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameEquipmentUnlockCancel, typeof(EquipmentLockRequest)));
        services.RegisterProtocolMessageHandler<EquipmentLockHandler, EquipmentLockRequest, GameEquipmentLockCommand>(
            ClientMessageType.GameEquipmentLock);
        services.RegisterProtocolMessageHandler<EquipmentLockHandler, EquipmentLockRequest, GameEquipmentLockCommand>(
            ClientMessageType.GameEquipmentUnlock);
        services.RegisterProtocolMessageHandler<EquipmentLockHandler, EquipmentLockRequest, GameEquipmentLockCommand>(
            ClientMessageType.GameEquipmentUnlockCancel);
        services.AddEquipmentUnlockCompletion();
    }
}
