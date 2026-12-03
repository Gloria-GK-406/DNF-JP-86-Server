using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SendChat;

internal static class FishingChat
{
    internal static (FishingAction Action, int Tier)? TryParse(ReadOnlySpan<byte> text)
    {
        if (!text.StartsWith("!fish"u8) || (text.Length > 5 && text[5] != (byte)' ')) return null;
        var command = Encoding.UTF8.GetString(text[5..]).Trim();
        return command switch
        {
            "bait" => (FishingAction.Bait, 0),
            "cast" or "cast 1" => (FishingAction.Cast, 1),
            "cast 2" => (FishingAction.Cast, 2),
            "cast 3" => (FishingAction.Cast, 3),
            "reel" => (FishingAction.Reel, 0),
            "cancel" => (FishingAction.Cancel, 0),
            "exchange" or "exchange 2" => (FishingAction.Exchange, 2),
            "exchange 3" => (FishingAction.Exchange, 3),
            _ => (FishingAction.Help, 0),
        };
    }

    internal static IReadOnlyList<IGameServerMessage> Replies(FishingResult result, FishingAction action, DateTimeOffset at)
    {
        var messages = new List<IGameServerMessage>();
        foreach (var debit in result.Debits ?? [])
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            messages.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], at))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
        }
        foreach (var group in (result.Delivery?.Inventory ?? []).GroupBy(item => A21InventoryLayout.ToGameSlot(item.Slot).Space))
            messages.Add(GameInventoryDelivery.Notification(new(group.Key,
                [.. group.GroupBy(item => item.Slot).Select(items => new InventoryItemState(null,
                    A21InventoryLayout.ToGameSlot(items.Key).Index, items.Last().Snapshot.ToCore()))], at)));
        var message = result.Message;
        if (action == FishingAction.Help)
            message += " !fish bait 领饵，!fish cast 1/2/3 抛竿，!fish reel 收竿，!fish cancel 取消，!fish exchange 2/3 兑换。";
        messages.Add(new GameServerNoticeMessage(message, GameServerNoticeModes.ChatLine));
        return messages;
    }
}
