using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AvatarTreatment;

public sealed record AvatarTreatmentRequest(GameMessageMetadata Metadata, ClientMessageType MessageType,
    ushort SourceSlot, ushort TargetSlot, AvatarOptionSelection? Selection, bool Valid) : IEffectSettlementRequest
{
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

public sealed record AvatarTreatmentResponse(bool Dye, ushort? TargetSlot = null, byte Option = 0,
    ushort Color1 = 0, ushort Color2 = 0) : IGameCmdMessage
{
    public ServerMessageType MessageType => Dye ? ServerMessageType.GameUseDye : ServerMessageType.GameAvatarOptionChange;
}

internal sealed class AvatarOptionChangeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 13
            ? new AvatarTreatmentRequest(metadata, ClientMessageType.GameAvatarOptionChange,
                BinaryPrimitives.ReadUInt16LittleEndian(body), BinaryPrimitives.ReadUInt16LittleEndian(body[6..]),
                new(BinaryPrimitives.ReadInt32LittleEndian(body[2..]), BinaryPrimitives.ReadInt32LittleEndian(body[8..]), body[12]), true)
            : new AvatarTreatmentRequest(metadata, ClientMessageType.GameAvatarOptionChange, 0, 0, null, false);
}

internal sealed class UseDyeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 4
            ? new AvatarTreatmentRequest(metadata, ClientMessageType.GameUseDye, BinaryPrimitives.ReadUInt16LittleEndian(body),
                BinaryPrimitives.ReadUInt16LittleEndian(body[2..]), null, true)
            : new AvatarTreatmentRequest(metadata, ClientMessageType.GameUseDye, 0, 0, null, false);
}

internal sealed class AvatarTreatmentEncoder : GameCmdMessageEncoder<AvatarTreatmentResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AvatarTreatmentResponse message)
    {
        if (message.TargetSlot is not { } slot) return OnePayload(message, new byte[] { 0, 0 });
        var body = new byte[message.Dye ? 11 : 4];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), slot);
        if (message.Dye)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(3), 4);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), message.Color1);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(9), message.Color2);
        }
        else body[3] = message.Option;
        return OnePayload(message, body);
    }
}

public sealed class AvatarTreatmentHandler(ICommandBus commands)
    : ClientMessageHandler<AvatarTreatmentRequest>, IProtocolCommandMessageHandler<GameAvatarTreatmentCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, AvatarTreatmentRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameAvatarTreatmentCommand(context, message), ct).ConfigureAwait(false);
}

public sealed record AvatarTreatmentCompleted(AvatarTreatmentReceipt Receipt) : INotification<AvatarTreatmentCompleted>;

public sealed class AvatarTreatmentCompletedHandler(ISelectedSessionDomainService sessions) : INotificationHandler<AvatarTreatmentCompleted>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        AvatarTreatmentCompleted notification, CancellationToken ct)
    {
        var receipt = notification.Receipt;
        if (recipient.CharacterId != receipt.Session.CharacterId || recipient.ConnectionId != receipt.Session.ConnectionId
            || !sessions.IsInWorld(receipt.Session)) return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([]);
        var target = receipt.Target;
        var detail = target.AvatarDetail!;
        var slot = A21InventoryLayout.ToGameSlot(receipt.Input.Target);
        List<IServerNetworkMessage> messages =
        [
            new AvatarTreatmentResponse(receipt.Input.Selection is null, checked((ushort)slot.Index),
                target.Attribute, detail.Color1, detail.Color2),
        ];
        foreach (var debit in receipt.Debits)
        {
            var source = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            messages.Add(debit.Remaining is { } core
                ? GameInventoryDelivery.Notification(new(source.Space, [new(null, source.Index, core)], receipt.At))
                : GameInventoryDelivery.ClearedSlotNotification(source.Space, source.Index, receipt.At));
        }
        messages.Add(GameInventoryDelivery.Notification(new(slot.Space,
            [new(target.ItemUid, slot.Index, target.ToCore(), detail)], receipt.At)));
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(messages);
    }
}

internal static class AvatarTreatmentRegistration
{
    internal static IServiceCollection AddAvatarTreatmentSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<AvatarOptionChangeDecoder>(ClientMessageType.GameAvatarOptionChange);
        services.AddGameCmdMessageDecoder<UseDyeDecoder>(ClientMessageType.GameUseDye);
        services.AddGameCmdMessageEncoder<AvatarTreatmentResponse, AvatarTreatmentEncoder>();
        services.AddNotificationHandler<AvatarTreatmentCompleted, AvatarTreatmentCompletedHandler>();
        services.AddProtocolCommandHandler<GameAvatarTreatmentCommand, AvatarTreatmentResult, GameAvatarTreatmentCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameAvatarOptionChange, typeof(AvatarTreatmentRequest)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameUseDye, typeof(AvatarTreatmentRequest)));
        services.RegisterProtocolMessageHandler<AvatarTreatmentHandler, AvatarTreatmentRequest, GameAvatarTreatmentCommand>(ClientMessageType.GameAvatarOptionChange);
        services.RegisterProtocolMessageHandler<AvatarTreatmentHandler, AvatarTreatmentRequest, GameAvatarTreatmentCommand>(ClientMessageType.GameUseDye);
        return services;
    }
}
