using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.SlotMachine;

internal sealed class SlotMachineChat(ISlotMachineDomainService slotMachine, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : IChatCommandParticipant
{
    public string Command => "!slot";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await TryHandleAsync(line.Execution, line.Recipient, line.Request, ct).ConfigureAwait(false) ? true : null;

    private const string Help = "[Slot] !slot | !slot start | !slot stop";

    internal async ValueTask<bool> TryHandleAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        SendChatRequest request, CancellationToken ct)
    {
        var text = Encoding.ASCII.GetString(request.Text).Trim();
        if (!text.Equals("!slot", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("!slot ", StringComparison.OrdinalIgnoreCase)) return false;
        if (GameRequestFreshness.IsStale(request.Metadata)) return true;

        var work = new CommandWorkUnitDeclaration("SlotMachineChat", [recipient]);
        var line = text.ToLowerInvariant() switch
        {
            "!slot" => Format(await units.ReadOnlyAsync(execution, work,
                token => slotMachine.PlayAsync(recipient.Session, SlotMachineAction.Status, token), ct).ConfigureAwait(false)),
            "!slot start" => Format(await units.WriteAsync(execution, work,
                (_, token) => slotMachine.PlayAsync(recipient.Session, SlotMachineAction.Start, token), ct).ConfigureAwait(false)),
            "!slot stop" => Format(await units.WriteAsync(execution, work,
                (_, token) => slotMachine.PlayAsync(recipient.Session, SlotMachineAction.Stop, token), ct).ConfigureAwait(false)),
            _ => Help,
        };
        var message = new ChatLineMessage(request.Mode, recipient.Session.WireUserId, Encoding.ASCII.GetBytes(line));
        await outbox.RegisterSessionExplicitAsync(recipient.Session, new([message], []), ct).ConfigureAwait(false);
        return true;
    }

    private static string Format(SlotMachineResult result)
    {
        var text = result.Status switch
        {
            SlotMachineStatus.Closed => "Event closed.",
            SlotMachineStatus.UnavailableHere => "Use in town on a normal channel.",
            SlotMachineStatus.Ready or SlotMachineStatus.Open when result.View is { Pending: true } => "Round ready. Use !slot stop.",
            SlotMachineStatus.NoPendingRound => "Start a round with !slot start.",
            SlotMachineStatus.NoRounds => "No rounds left today.",
            SlotMachineStatus.Settled when result.Payout is { ItemId: > 0 } payout =>
                $"Reels {payout.Reels.First + 1}-{payout.Reels.Second + 1}-{payout.Reels.Third + 1}. Item {payout.ItemId} x{payout.Count} sent to mail.",
            SlotMachineStatus.Settled => "Pieces did not match.",
            _ => "Use !slot start to begin.",
        };
        var quota = result.View is { } view
            ? $" Remaining {view.Remaining}/{view.DailyRounds}. Recommended clears {view.RecommendedClears}." : "";
        return "[Slot] " + text + quota;
    }
}
