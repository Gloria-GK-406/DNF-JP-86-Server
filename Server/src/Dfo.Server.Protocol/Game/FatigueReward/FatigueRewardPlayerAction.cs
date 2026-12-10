using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.FatigueReward;

/// <summary>The native button and the chat entry share the same transactional claim.</summary>
internal static class FatigueRewardPlayerAction
{
    public static async ValueTask<bool> TryHandleChatAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        ReadOnlyMemory<byte> text, IFatigueRewardDomainService rewards, ICommandWorkUnits units, IGameCommandOutbox outbox,
        TimeProvider clock, CancellationToken ct)
    {
        if (text.Span.SequenceEqual("!fatigue claim"u8))
        {
            await ClaimAsync(execution, recipient, native: false, rewards, units, outbox, ct).ConfigureAwait(false);
            return true;
        }
        if (!text.Span.SequenceEqual("!fatigue"u8)) return false;
        var state = await units.ReadOnlyAsync(execution, new("fatigue-reward-status", [recipient]),
            token => rewards.ReadAsync(recipient.Session.AccountId, clock.GetUtcNow(), token), ct).ConfigureAwait(false);
        var textStatus = state.Active
            ? $"疲劳奖励 {state.Progress.Points}/{state.Required}。{(state.Progress.Claimed ? "今日已领取。" : "达标后回城输入 !fatigue claim 领取。")}"
            : "疲劳奖励活动当前未开放。";
        await NotifyAsync(outbox, recipient, textStatus, ct).ConfigureAwait(false);
        if (state.NativeWindow)
            await outbox.RegisterSessionNotiAsync(recipient.Session, new FatigueRewardProgressMessage(state), ct).ConfigureAwait(false);
        return true;
    }

    public static async ValueTask<bool> ClaimAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient, bool native,
        IFatigueRewardDomainService rewards, ICommandWorkUnits units, IGameCommandOutbox outbox, CancellationToken ct)
    {
        if (recipient.Metadata is { } meta && GameRequestFreshness.IsStale(meta)) return false;
        var result = await units.WriteAsync(execution, new("fatigue-reward-claim", [recipient]),
            (_, token) => rewards.ClaimAsync(recipient.Session, native, token), ct).ConfigureAwait(false);
        // The A21 success handler redraws from the latest notification state.
        if (native || result.State.NativeWindow)
            await outbox.RegisterSessionNotiAsync(recipient.Session, new FatigueRewardProgressMessage(result.State), ct).ConfigureAwait(false);
        if (native)
            await outbox.RegisterSessionCmdAsync(recipient.Session, new ClaimFatigueRewardResponse(result.Status), ct).ConfigureAwait(false);
        var notice = result.Status switch
        {
            FatigueRewardClaimStatus.Claimed => "疲劳奖励已寄到当前角色的邮箱。",
            FatigueRewardClaimStatus.OutsideTown => "请回城后领取疲劳奖励。",
            FatigueRewardClaimStatus.InsufficientFatigue => $"疲劳奖励 {result.State.Progress.Points}/{result.State.Required}，尚未达标。",
            FatigueRewardClaimStatus.AlreadyClaimed => "此账号今日已领取疲劳奖励。",
            FatigueRewardClaimStatus.ChatOnly => "本期疲劳奖励请在城镇输入 !fatigue claim 领取。",
            _ => "疲劳奖励活动当前未开放。",
        };
        await NotifyAsync(outbox, recipient, notice, ct).ConfigureAwait(false);
        return result.Status == FatigueRewardClaimStatus.Claimed;
    }

    private static ValueTask NotifyAsync(IGameCommandOutbox outbox, SelectedSessionRecipient recipient, string text, CancellationToken ct) =>
        outbox.RegisterSessionNotiAsync(recipient.Session, new GameServerNoticeMessage(text, GameServerNoticeModes.ChatLine), ct);
}
