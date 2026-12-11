using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.DiceBoard;

/// <summary>Player entry for the candidate board through the existing ordinary chat messages.</summary>
internal sealed class DiceBoardChat(IDiceBoardDomainService diceBoard, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : IChatCommandParticipant
{
    public string Command => "!dice";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await TryHandleAsync(line.Execution, line.Recipient, line.Request, ct).ConfigureAwait(false) ? true : null;

    public async ValueTask<bool> TryHandleAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        SendChatRequest request, CancellationToken ct)
    {
        var text = Encoding.ASCII.GetString(request.Text).Trim();
        var args = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0 || !args[0].Equals("!dice", StringComparison.OrdinalIgnoreCase)) return false;
        if (GameRequestFreshness.IsStale(request.Metadata)) return true;

        var open = args.Length == 2 && args[1].Equals("open", StringComparison.OrdinalIgnoreCase);
        var action = args.Length switch
        {
            1 => DiceBoardAction.Show,
            2 when open => DiceBoardAction.Show,
            2 when args[1].Equals("leave", StringComparison.OrdinalIgnoreCase) => DiceBoardAction.Leave,
            3 when args[1].Equals("roll", StringComparison.OrdinalIgnoreCase) => DiceBoardAction.Roll,
            _ => DiceBoardAction.Help,
        };
        var turn = action == DiceBoardAction.Roll ? args[2] : null;
        var result = await units.WriteAsync(execution, new("DiceBoard", [recipient]),
            (_, token) => diceBoard.PlayAsync(recipient.Session, action, turn, token), ct).ConfigureAwait(false);

        var message = new ChatLineMessage(request.Mode, recipient.Session.WireUserId, Encoding.ASCII.GetBytes(Format(result)));
        IReadOnlyList<IGameServerMessage> frames = open && result.Status == DiceBoardStatus.Ready
            ? [new DiceBoardNativeReply(ServerMessageType.GameDiceBoardInfo, result), message]
            : [message];
        await outbox.RegisterSessionExplicitAsync(recipient.Session, new(frames, []), ct).ConfigureAwait(false);
        return true;
    }

    private static string Format(DiceBoardResult result)
    {
        var action = result.Status switch
        {
            DiceBoardStatus.Ready when result.View is { } ready => FormatBoard(ready),
            DiceBoardStatus.Closed => "Event closed.",
            DiceBoardStatus.TownOnly => "Enter town to play.",
            DiceBoardStatus.StaleTurn => "Turn expired. Use the current code.",
            DiceBoardStatus.NoRolls => "No rolls. Spend fatigue or wait for the daily reset.",
            DiceBoardStatus.Rolled => FormatRoll(result.Roll!),
            DiceBoardStatus.Left => "Board closed. !dice to resume.",
            DiceBoardStatus.Help => "!dice open | !dice | !dice roll <code> | !dice leave",
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
        if (result.View is not { } view) return $"[Dice] {action}";
        var bonus = view.Bonus ? " + bonus" : "";
        return FormattableString.Invariant($"[Dice] {action} | spot {view.Position}/{view.Tiles.Length - 1} | laps {view.Laps} | rolls {view.Rolls}{bonus} | !dice roll {view.TurnCode}");
    }

    private static string FormatBoard(DiceBoardView view)
    {
        var board = string.Join(' ', view.Tiles.Select(tile => tile switch
        {
            DiceBoardTile.Start => 'S',
            DiceBoardTile.Ordinary => '.',
            DiceBoardTile.Gold => 'G',
            DiceBoardTile.ExtraRoll => 'R',
            DiceBoardTile.KakunRequest => 'K',
            _ => throw new ArgumentOutOfRangeException(nameof(tile)),
        }));
        return $"Board: {board} (G: gold, R: extra roll, K: flower shop).";
    }

    internal static string FormatRoll(DiceBoardRoll roll)
    {
        var effect = roll.Tile switch
        {
            DiceBoardTile.Gold => " Gold tile.",
            DiceBoardTile.ExtraRoll => " Extra roll +1.",
            DiceBoardTile.KakunRequest => " Moved to the flower shop.",
            _ => "",
        };
        var lap = roll.CompletedLap ? " Lap completed." : "";
        var mail = roll.MailedGold > 0 ? FormattableString.Invariant($" Mailed {roll.MailedGold} gold.") : "";
        return FormattableString.Invariant($"Rolled {roll.First}+{roll.Second}.{effect}{lap}{mail}");
    }
}
