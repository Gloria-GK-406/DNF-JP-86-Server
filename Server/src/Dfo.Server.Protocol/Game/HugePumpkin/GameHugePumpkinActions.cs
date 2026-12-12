using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.HugePumpkin;

internal sealed class GameHugePumpkinActions(ISelectedSessionDomainService sessions, IHugePumpkinDomainService pumpkin,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GamePumpkinInfoCommand, bool>, ICommandHandler<GamePumpkinHitCommand, bool>
{
    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GamePumpkinInfoCommand command, CancellationToken ct) =>
        RunNativeAsync(execution, command.Dispatch, command.Input.Metadata, HugePumpkinAction.Status, ct);

    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GamePumpkinHitCommand command, CancellationToken ct) =>
        RunNativeAsync(execution, command.Dispatch, command.Input.Metadata, HugePumpkinAction.Hit, ct);

    private ValueTask<bool> RunNativeAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        GameMessageMetadata metadata, HugePumpkinAction action, CancellationToken ct)
    {
        var connection = dispatch.Connection;
        if (sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return ValueTask.FromResult(false);
        return HugePumpkinCommandFlow.RunAsync(execution, new(session, connection, metadata), action,
            pumpkin, units, outbox, clock.GetUtcNow(), ct);
    }
}

internal static class HugePumpkinCommandFlow
{
    internal static async ValueTask<bool> RunAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        HugePumpkinAction action, IHugePumpkinDomainService pumpkin, ICommandWorkUnits units,
        IGameCommandOutbox outbox, DateTimeOffset now, CancellationToken ct)
    {
        if (action != HugePumpkinAction.Status && recipient.Metadata is { } metadata && GameRequestFreshness.IsStale(metadata))
            return false;
        var session = recipient.Session;
        var result = action == HugePumpkinAction.Status
            ? await units.ReadOnlyAsync(execution, new("HugePumpkinStatus", [recipient]),
                token => pumpkin.ActAsync(session, action, now, token), ct)
            : await units.WriteAsync(execution, new("HugePumpkinAction", [recipient]),
                (_, token) => pumpkin.ActAsync(session, action, now, token), ct);

        List<IGameServerMessage> frames = [];
        if (result.Debit is { } debit)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], now))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now));
        }
        frames.AddRange(ItemGrantWireProjection.InventoryFrames(result.Delivery, now));
        // The A21 hit response refreshes the window's axe count from the client inventory.
        frames.Add(new PumpkinResponse(action, result));
        if (action == HugePumpkinAction.Hit)
            frames.Add(new GameServerNoticeMessage(Notice(result), GameServerNoticeModes.ChatLine));
        await outbox.RegisterExplicitAsync(session.ConnectionId, new(frames, []), ct);
        return true;
    }

    private static string Notice(HugePumpkinResult result)
    {
        var hp = $"HP {result.RemainingHp}/{result.MaximumHp}";
        var overflow = result.Delivery?.MailedCount > 0 ? "奖励已寄到邮箱。" : "";
        var stage = result.StageReward > 0 ? $"阶段奖励：南瓜糖果 ×{result.StageReward}，请查收邮件。" : "";
        return result.Outcome switch
        {
            HugePumpkinOutcome.Closed => "巨型南瓜活动尚未开放。",
            HugePumpkinOutcome.TownOnly => "请在城镇结束交易或收起摊位后参加巨型南瓜活动。",
            HugePumpkinOutcome.LevelTooLow => "巨型南瓜活动需要角色达到 20 级。",
            HugePumpkinOutcome.NoAxe => "需要携带有效的魔法斧子。通关推荐地下城可获得斧子。",
            HugePumpkinOutcome.Defeated => "本期巨型南瓜已击破。",
            HugePumpkinOutcome.Hit => $"巨型南瓜：{hp}，获得南瓜碎片 ×1。{overflow}{stage}",
            _ => $"巨型南瓜：{hp}。",
        };
    }
}
