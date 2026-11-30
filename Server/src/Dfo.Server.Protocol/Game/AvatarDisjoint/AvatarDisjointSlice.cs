using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.AvatarDisjoint;

public sealed record AvatarDisjointRequest(GameMessageMetadata Metadata, BusinessSlot? Source, int ExpectedItemId)
    : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameAvatarDisjoint;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class AvatarDisjointDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 6) return new AvatarDisjointRequest(metadata, null, 0);
        var slot = BinaryPrimitives.ReadUInt16LittleEndian(body);
        var itemId = BinaryPrimitives.ReadInt32LittleEndian(body[2..]);
        try
        {
            return new AvatarDisjointRequest(metadata, A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Avatar, slot)), itemId);
        }
        catch (InventorySlotMappingException)
        {
            return new AvatarDisjointRequest(metadata, null, itemId);
        }
    }
}

public sealed record AvatarDisjointResponse(AvatarDisjointReceipt? Receipt, byte Error = 0x13) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAvatarDisjoint;
}

internal sealed class AvatarDisjointEncoder : GameCmdMessageEncoder<AvatarDisjointResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AvatarDisjointResponse message)
    {
        if (message.Receipt is not { } receipt) return OnePayload(message, GameCmdEnvelope.Refuse(message.Error));
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)1);
        writer.Write(checked((ushort)A21InventoryLayout.ToGameSlot(receipt.Source).Index));
        writer.Write(checked((ushort)receipt.Rewards.Count));
        foreach (var reward in receipt.Rewards)
        {
            writer.Write(checked((ushort)A21InventoryLayout.ToGameSlot(reward.Slot).Index));
            writer.Write(reward.Item.ItemId);
            writer.Write(reward.Count);
        }
        return OnePayload(message, stream.ToArray());
    }
}

public sealed class AvatarDisjointHandler(ICommandBus commands) : ClientMessageHandler<AvatarDisjointRequest>,
    IProtocolCommandMessageHandler<GameAvatarDisjointCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, AvatarDisjointRequest message, CancellationToken ct)
        => await commands.SendAsync(new GameAvatarDisjointCommand(context, message), ct).ConfigureAwait(false);
}

public sealed record AvatarDisjointCompleted(AvatarDisjointReceipt Receipt) : INotification<AvatarDisjointCompleted>;

public sealed class AvatarDisjointCompletedHandler(ISelectedSessionDomainService sessions)
    : INotificationHandler<AvatarDisjointCompleted>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        AvatarDisjointCompleted notification, CancellationToken ct)
    {
        var receipt = notification.Receipt;
        if (recipient.CharacterId != receipt.Session.CharacterId || recipient.ConnectionId != receipt.Session.ConnectionId
            || !sessions.IsInWorld(receipt.Session))
            return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([]);

        var source = A21InventoryLayout.ToGameSlot(receipt.Source);
        var rewards = receipt.Rewards.Select(row => new InventoryItemState(null,
            A21InventoryLayout.ToGameSlot(row.Slot).Index, row.Item.ToCore())).ToArray();
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(
        [
            new AvatarDisjointResponse(receipt),
            GameInventoryDelivery.ClearedSlotNotification(source.Space, source.Index, receipt.At),
            GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(InventoryContainerType.Main, rewards, receipt.At)),
        ]);
    }
}
