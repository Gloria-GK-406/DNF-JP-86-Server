using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Bingo;

/// <summary>Private text entry for the bingo candidate through the existing area-chat route.</summary>
internal sealed class BingoChat(IBingoDomainService bingo, IBingoNativeDomainService nativeBingo,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : IChatCommandParticipant
{
    public string Command => "!bingo";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await TryHandleAsync(line.Execution, line.Recipient, line.Request, ct).ConfigureAwait(false) ? true : null;

    public async ValueTask<bool> TryHandleAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        SendChatRequest request, CancellationToken ct)
    {
        var text = Encoding.ASCII.GetString(request.Text).Trim();
        const string prefix = "!bingo";
        if (!text.Equals(prefix, StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase))
            return false;
        if (GameRequestFreshness.IsStale(request.Metadata)) return true;

        var args = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 2 && args[1].Equals("claim", StringComparison.OrdinalIgnoreCase))
        {
            await ClaimCompletedAsync(execution, recipient, ct).ConfigureAwait(false);
            return true;
        }
        if (args.Length == 1 && await nativeBingo.ViewAsync(recipient.Session, clock.GetUtcNow(), ct).ConfigureAwait(false)
            is { RewardPending: true } pending)
        {
            await outbox.RegisterExplicitAsync(recipient.Session.ConnectionId, new(
                [.. BingoNativeFrames.Synchronize(pending),
                    new GameServerNoticeMessage(BingoNativeFrames.ClaimHint, GameServerNoticeModes.ChatLine)], []), ct)
                .ConfigureAwait(false);
            return true;
        }

        var number = 0;
        var action = BingoAction.Help;
        if (args.Length == 1) action = BingoAction.Show;
        else if (args.Length == 3 && int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out number))
            action = args[1].ToLowerInvariant() switch { "open" => BingoAction.Open, "claim" => BingoAction.Claim, _ => BingoAction.Help };

        var result = await units.WriteAsync(execution, new("BingoChat", [recipient]),
            (_, token) => bingo.PlayAsync(recipient.Session, action, number, token), ct).ConfigureAwait(false);
        var line = new GameServerNoticeMessage(Format(result), GameServerNoticeModes.ChatLine);
        await outbox.RegisterExplicitAsync(recipient.Session.ConnectionId, new([line], []), ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask ClaimCompletedAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        CancellationToken ct)
    {
        var result = await units.WriteAsync(execution, new("BingoChatClaim", [recipient], Footprint: CommandFootprintMode.NonRequest),
            (unit, token) => nativeBingo.PlayAsync(recipient.Session, BingoNativeAction.ClaimCompleted, 0, unit.Footprint, token), ct)
            .ConfigureAwait(false);
        var text = result.Status switch
        {
            BingoNativeStatus.Ok => "数字解密奖励已发到邮箱。",
            BingoNativeStatus.AlreadyDone => "本轮数字解密奖励已领取。",
            BingoNativeStatus.NotEarned => "集齐八条解密线后即可领取。",
            _ => "当前无法领取原生棋盘奖励。文字版使用 !bingo claim <1-8>。",
        };
        List<IGameServerMessage> frames = [new GameServerNoticeMessage(text, GameServerNoticeModes.ChatLine)];
        if (result.View is { } view)
            frames.Add(new BingoNativeSnapshotMessage(view));
        await outbox.RegisterSessionExplicitAsync(recipient.Session, new(frames, []), ct).ConfigureAwait(false);
    }

    private const string Instructions = "!bingo open <1-5> | !bingo claim <1-8>";

    private static string Format(BingoResult result)
    {
        var action = result.Status switch
        {
            BingoStatus.Closed => "Event closed.",
            BingoStatus.Opened => $"Marked {result.Number}.",
            BingoStatus.NoCube => "No cube. Clear a recommended dungeon.",
            BingoStatus.EmptyBand => "That band has no unmarked cells.",
            BingoStatus.Claimed => "Reward sent to your mailbox.",
            BingoStatus.NotEarned => "That stage is not earned yet.",
            BingoStatus.AlreadyClaimed => "That stage was already claimed.",
            BingoStatus.Help => Instructions,
            BingoStatus.NativeBoard => "Use the native Bingo event icon.",
            _ => "",
        };
        if (result.View is not { } view) return $"[Bingo] {action}";

        var progress = view.Progress;
        var cells = progress.Board.Select((value, index) => (progress.Marks & (1 << index)) == 0 ? $"{value}" : $"{value}*");
        var board = string.Join(" / ", cells.Chunk(3).Select(row => string.Join(" ", row)));
        var claimed = string.Join(",", Enumerable.Range(1, 8).Where(stage => (progress.ClaimedStages & (1 << (stage - 1))) != 0));
        var status = $"{board} | cubes {progress.Cubes} | daily {progress.Earned}/{view.DailyLimit} | lines {view.Lines}/8 | claimed {claimed} | {view.GoldPerLine} gold/stage";
        return string.IsNullOrEmpty(action) ? $"[Bingo] {status} | {Instructions}" : $"[Bingo] {action} {status}";
    }
}
