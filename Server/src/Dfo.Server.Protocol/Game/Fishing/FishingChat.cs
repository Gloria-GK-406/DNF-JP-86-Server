using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Fishing;

internal sealed class FishingChat(ISelectedSessionDomainService sessions, IFishingDomainService fishing, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider clock) : IChatCommandParticipant
{
    public string Command => "!fish";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct)
    {
        if (TryParse(line.Request.Text) is not { } input) return null;
        if (GameRequestFreshness.IsStale(line.Request.Metadata)) return false;
        var speaker = line.Recipient.Session;
        var result = await units.WriteAsync(line.Execution, new("Fishing", [line.Recipient]), async (unit, token) =>
        {
            try
            {
                return await fishing.PlayAsync(speaker, input.Action, input.Tier, clock.GetUtcNow(), token).ConfigureAwait(false);
            }
            catch (ContainerAdditionException ex) when (ex.Reason == ContainerAdditionFailure.NoRoom)
            {
                unit.RequireRollback();
                return new FishingResult("背包空间不足，未扣除鱼饵或鱼获。");
            }
        }, ct).ConfigureAwait(false);
        if (sessions.IsInWorld(speaker))
            await outbox.RegisterExplicitAsync(line.Dispatch.Connection.ConnectionId, new(Replies(result, clock.GetUtcNow()), []), ct)
                .ConfigureAwait(false);
        return true;
    }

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

    internal static IReadOnlyList<IGameServerMessage> Replies(FishingResult result, DateTimeOffset at)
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
        messages.Add(new GameServerNoticeMessage(result.Message, GameServerNoticeModes.ChatLine));
        return messages;
    }
}
