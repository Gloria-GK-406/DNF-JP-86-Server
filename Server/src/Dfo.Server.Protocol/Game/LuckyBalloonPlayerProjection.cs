using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.LuckyBalloon;

namespace Dfo.Server.Protocol.Game;

internal static class LuckyBalloonPlayerProjection
{
    internal static bool TryParseChat(ReadOnlySpan<byte> text, out LuckyBalloonAction action, out bool openWindow)
    {
        openWindow = text.SequenceEqual("!balloon ui"u8);
        action = new(LuckyBalloonActionKind.Status);
        if (openWindow || text.SequenceEqual("!balloon"u8)) return true;
        if (text.SequenceEqual("!balloon box"u8))
        {
            action = new(LuckyBalloonActionKind.OpenBox);
            return true;
        }
        if (text.SequenceEqual("!balloon reset"u8))
        {
            action = new(LuckyBalloonActionKind.Reset);
            return true;
        }
        if (text.Length != 10 || !text.StartsWith("!balloon "u8) || text[^1] is < (byte)'1' or > (byte)'4')
            return false;
        action = new(LuckyBalloonActionKind.Throw, text[^1] - '1');
        return true;
    }

    internal static bool Succeeded(LuckyBalloonResult result) =>
        result.Outcome is LuckyBalloonOutcome.Status or LuckyBalloonOutcome.Hit or LuckyBalloonOutcome.Reset;

    internal static IGameServerMessage[] BoxMessages(LuckyBalloonBoxOpened box) =>
        [new LuckyBalloonDartState(box.Color, box.State.Darts[box.Color]), new LuckyBalloonBoardMessage(box.State),
            new GameServerNoticeMessage($"[8周年幸运气球] 获得一枚{"红黄蓝绿"[box.Color]}色飞镖。", GameServerNoticeModes.ChatLine)];

    internal static GameExplicitMessageDelivery Compose(LuckyBalloonResult result, bool nativeAck = false, bool openWindow = false)
    {
        var messages = new List<IGameServerMessage>();
        if (nativeAck)
            messages.Add(new LuckyBalloonAck(Succeeded(result), result.Outcome == LuckyBalloonOutcome.Hit && result.State is { Complete: true }));
        if (result.State is { } state)
        {
            if (openWindow) messages.Add(new LuckyBalloonDartState(0, state.Darts[0]));
            messages.Add(new LuckyBalloonBoardMessage(state));
        }
        messages.Add(new GameServerNoticeMessage(Describe(result), GameServerNoticeModes.ChatLine));
        return new(messages, []);
    }

    private static string Describe(LuckyBalloonResult result)
    {
        var message = result.Outcome switch
        {
            LuckyBalloonOutcome.Status => "右键使用飞镖礼盒，或输入 !balloon box；输入 !balloon 1 至 4 投镖，!balloon reset 重置。",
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
