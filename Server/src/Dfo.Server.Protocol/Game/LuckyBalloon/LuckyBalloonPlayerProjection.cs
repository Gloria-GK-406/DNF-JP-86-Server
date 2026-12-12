using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

internal static class LuckyBalloonPlayerProjection
{
    internal static bool Succeeded(LuckyBalloonResult result) =>
        result.Outcome is LuckyBalloonOutcome.Hit or LuckyBalloonOutcome.Reset;

    internal static GameExplicitMessageDelivery Compose(LuckyBalloonResult result)
    {
        var messages = new List<IGameServerMessage>();
        messages.Add(new LuckyBalloonAck(Succeeded(result), result.Outcome == LuckyBalloonOutcome.Hit && result.State is { Complete: true }));
        if (result.Inventory is { } inventory)
            messages.AddRange(GameInventoryDelivery.Notifications(inventory));
        if (result.State is { } state) messages.Add(new LuckyBalloonBoardMessage(state));
        messages.Add(new GameServerNoticeMessage(Describe(result), GameServerNoticeModes.ChatLine));
        return new(messages, []);
    }

    private static string Describe(LuckyBalloonResult result)
    {
        var message = result.Outcome switch
        {
            LuckyBalloonOutcome.Hit => $"打破 {result.Popped} 个气球。"
                + (result.RewardedColors > 0 ? $"完成 {result.RewardedColors} 色，奖励已寄送。" : ""),
            LuckyBalloonOutcome.Reset => "气球盘已重置。",
            LuckyBalloonOutcome.Closed => "幸运气球当前未开放。",
            LuckyBalloonOutcome.NotInTown => "请回到城镇再玩幸运气球。",
            LuckyBalloonOutcome.NoDart => "该色飞镖已用尽，可在推荐地下城刷飞镖礼盒。",
            LuckyBalloonOutcome.NoTarget => "该色气球已全部打破。",
            LuckyBalloonOutcome.ResetUnavailable => "已有破球且达到通关门槛后可重置，每周最多三次。",
            LuckyBalloonOutcome.Duplicate => "重复请求已略过。",
            _ => "无效的幸运气球操作。",
        };
        if (result.State is not { } state) return $"[幸运气球] {message}";
        var remaining = Enumerable.Range(0, 4).Select(color => state.Cells.Count(cell => cell.Color == color && !cell.Popped));
        return $"[幸运气球] {message} 1–4 号飞镖 {string.Join("/", state.Darts)}，剩余气球 {string.Join("/", remaining)}。"
            + $"本周通关 {state.WeeklyClears}，每 {state.ClearsPerReset} 次可重置，已用 {state.Resets}/{state.WeeklyResetLimit}。";
    }
}
