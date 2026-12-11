using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Farm;

internal sealed class FarmChat(IFarmDomainService farm, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : IChatCommandParticipant
{
    public string Command => "!farm";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await TryHandleAsync(line.Execution, line.Recipient, line.Request, ct).ConfigureAwait(false) ? true : null;

    private const string Prefix = "!farm";
    private const string Instructions = "!farm plant <plot> | !farm tend <plot> <point> | !farm expand <level> | !farm feed";
    public async ValueTask<bool> TryHandleAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        SendChatRequest request, CancellationToken ct)
    {
        var text = Encoding.ASCII.GetString(request.Text).Trim();
        if (!text.Equals(Prefix, StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith(Prefix + " ", StringComparison.OrdinalIgnoreCase)) return false;
        if (GameRequestFreshness.IsStale(request.Metadata)) return true;
        var result = await units.WriteAsync(execution, new("FarmChat", [recipient]),
            (_, token) => farm.PlayAsync(recipient.Session, Parse(text), token), ct).ConfigureAwait(false);
        var frames = FarmProjection.Messages(result, clock.GetUtcNow());
        frames.Add(new ChatLineMessage(request.Mode, recipient.Session.WireUserId, Encoding.ASCII.GetBytes(Format(result))));
        await outbox.RegisterExplicitAsync(recipient.Session.ConnectionId, new(frames, []), ct).ConfigureAwait(false);
        return true;
    }
    private static FarmMove Parse(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 1) return new(FarmAction.Show);
        var action = words[1].ToLowerInvariant();
        if (words.Length == 2 && action == "feed") return new(FarmAction.Feed);
        if (words.Length < 3 || !TryNumber(words[2], out var number)) return new(FarmAction.Help);
        if (words.Length == 4 && action == "tend" && TryNumber(words[3], out var point)) return new(FarmAction.Tend, number, point);
        return words.Length == 3 ? action switch
        {
            "plant" => new(FarmAction.Plant, number), "expand" => new(FarmAction.Expand, Target: number),
            _ => new(FarmAction.Help),
        } : new(FarmAction.Help);
    }
    private static bool TryNumber(string value, out int number) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    private static string Format(FarmResult result)
    {
        if (result.View is not { } view) return $"[Farm] {result.Status} | {Instructions}";
        var plots = string.Join(" ", view.Plots.Select((point, i) => $"{i + 1}:{(point == 0 ? "-" : $"Lv{1 + (point - 1) / 10}+{(point - 1) % 10}")}"));
        return $"[Farm] {result.Status} | Lv {view.Level} | score {view.Score} | {plots} | refill {view.SecondsToFeed}s | claims {view.FeedClaims}/{view.FeedClaimLimit}";
    }
}
