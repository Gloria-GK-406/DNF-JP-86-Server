using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.Beanstalk;

internal static class BeanstalkFeedProjection
{
    internal static IGameServerMessage[] Messages(IGameCmdMessage reply, int slot, BeanstalkFeedResult result, DateTimeOffset at)
    {
        var inventory = result.Debit.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new(InventoryContainerType.Main, [new(null, slot, remaining)], at))
            : GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, slot, at);
        return [reply, inventory, new BeanstalkStageMessage(result.Stage)];
    }
}

internal sealed record BeanstalkStageMessage(int Stage) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049D;

    internal override byte[] EncodeBody()
    {
        // A21 reads discriminator 0, short form 0, then a 32-byte block whose first word is the stage.
        var body = new byte[37];
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), Stage);
        return body;
    }
}
