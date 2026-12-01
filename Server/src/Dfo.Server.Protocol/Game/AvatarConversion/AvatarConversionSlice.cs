using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AvatarConversion;

internal static class AvatarConversionRegistration
{
    internal const string EnabledSetting = "AvatarConversion:Enabled";

    internal static void AddAvatarConversionSlice(this IServiceCollection services, bool enabled)
    {
        services.AddGameCmdMessageEncoder<AvatarConversionResponse, AvatarConversionEncoder>();
        services.AddNotificationHandler<AvatarConversionCompleted, AvatarConversionCompletedHandler>();
        if (enabled) services.AddAvatarConversionEndpoint();
    }

    internal static void AddAvatarConversionEndpoint(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<AvatarConversionDecoder>(ClientMessageType.GameAvatarConversion);
        services.AddProtocolCommandHandler<GameAvatarConversionCommand, AvatarConversionResult, GameAvatarConversionCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameAvatarConversion, typeof(AvatarConversionRequest)));
        services.RegisterProtocolMessageHandler<AvatarConversionHandler, AvatarConversionRequest, GameAvatarConversionCommand>(
            ClientMessageType.GameAvatarConversion);
    }
}

public sealed record AvatarConversionRequest(GameMessageMetadata Metadata, AvatarConversionInput? Input) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameAvatarConversion;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class AvatarConversionDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new AvatarConversionRequest(metadata, AvatarConversionRequestBody.Decode(body));
}

public sealed record AvatarConversionResponse(AvatarConversionReceipt? Receipt) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAvatarConversion;
}

internal sealed class AvatarConversionEncoder : GameCmdMessageEncoder<AvatarConversionResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AvatarConversionResponse message)
    {
        // The native handler returns immediately on failure. No case-specific reason is known.
        if (message.Receipt is not { } receipt)
            return OnePayload(message, GameCmdEnvelope.Refuse(0));

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(checked((byte)receipt.Consumed.Length));
        foreach (var part in receipt.Consumed)
        {
            var slot = A21InventoryLayout.ToGameSlot(part);
            writer.Write((byte)slot.Space);
            writer.Write(checked((ushort)slot.Index));
            writer.Write((byte)1);
        }
        writer.Write(checked((ushort)A21InventoryLayout.ToGameSlot(receipt.Destination).Index));
        writer.Write(receipt.Output.ItemId);
        // The candidate response uses the permanent value and the same u16 ability as the avatar list.
        writer.Write(0u);
        writer.Write((ushort)receipt.Output.Attribute);
        var detail = receipt.Output.AvatarDetail ?? throw new InvalidDataException("Missing converted avatar detail.");
        AvatarJewelSocketOnTheWire.WriteJewelRun(writer, detail.JewelSocket);
        writer.Write(sizeof(uint));
        writer.Write((ushort)detail.Color1);
        writer.Write((ushort)detail.Color2);
        return OnePayload(message, GameCmdEnvelope.Accept(stream.ToArray()));
    }
}

public sealed class AvatarConversionHandler(ICommandBus commands) : ClientMessageHandler<AvatarConversionRequest>,
    IProtocolCommandMessageHandler<GameAvatarConversionCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, AvatarConversionRequest request, CancellationToken ct)
        => await commands.SendAsync(new GameAvatarConversionCommand(context, request), ct).ConfigureAwait(false);
}

public sealed record AvatarConversionCompleted(AvatarConversionReceipt Receipt) : INotification<AvatarConversionCompleted>;

public sealed class AvatarConversionCompletedHandler(ISelectedSessionDomainService sessions) : INotificationHandler<AvatarConversionCompleted>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        AvatarConversionCompleted notification, CancellationToken ct)
    {
        var receipt = notification.Receipt;
        if (recipient.CharacterId != receipt.Session.CharacterId || recipient.ConnectionId != receipt.Session.ConnectionId
            || !sessions.IsInWorld(receipt.Session))
            return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([]);

        var destination = A21InventoryLayout.ToGameSlot(receipt.Destination);
        var item = receipt.Output;
        var update = GameInventoryDelivery.Notification(new(destination.Space,
            [new InventoryItemState(item.ItemUid, destination.Index, item.ToCore(), item.AvatarDetail)], receipt.At));
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([new AvatarConversionResponse(receipt), update]);
    }
}
