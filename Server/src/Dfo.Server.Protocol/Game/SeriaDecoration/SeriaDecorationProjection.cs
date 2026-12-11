using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal static class SeriaDecorationProjection
{
    internal static List<IGameServerMessage> Messages(SeriaDecorationResult result, DateTimeOffset at)
    {
        var frames = new List<IGameServerMessage>();
        if (result.Debit is { } debit)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space,
                    [new InventoryItemState(null, slot.Index, remaining)], at))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
        }
        if (result.Outcome is SeriaDecorationOutcome.Viewed or SeriaDecorationOutcome.Decorated)
            frames.Add(new SeriaDecorationStage(checked((ushort)result.Stage)));
        return frames;
    }
}

internal sealed record SeriaDecorationStage(ushort Stage) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x01C4;

    internal override byte[] EncodeBody()
    {
        var body = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(body, Stage);
        return body;
    }
}
