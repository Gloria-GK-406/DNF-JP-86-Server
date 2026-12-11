using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

internal sealed class LuckyBalloonChat(ILuckyBalloonDomainService balloons, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock) : IChatCommandParticipant
{
    public string Command => "!balloon";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        LuckyBalloonPlayerProjection.TryParseChat(line.Request.Text, out var action, out var openWindow)
            ? await PlayAsync(line.Execution, line.Recipient, line.Request.Metadata, action, openWindow, ct).ConfigureAwait(false)
            : null;

    private async ValueTask<bool> PlayAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        GameMessageMetadata metadata, LuckyBalloonAction action, bool openWindow, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        var stale = action.Kind != LuckyBalloonActionKind.Status && GameRequestFreshness.IsStale(metadata);
        if (action.Kind == LuckyBalloonActionKind.OpenBox)
        {
            if (stale) return false;
            var opened = await units.WriteAsync<(bool Opened, GameExplicitMessageDelivery? Delivery)>(
                execution, new("LuckyBalloonOpenBox", [recipient], Footprint: CommandFootprintMode.NonRequest), async (unit, token) =>
            {
                var result = await balloons.OpenCarriedBoxAsync(recipient.Session, unit.Footprint, token).ConfigureAwait(false);
                if (result is not { Outcome: LuckyBalloonBoxOpened box, OpeningReceipt: { } receipt }) return (false, null);
                return (true, new([.. GameInventoryDelivery.Notifications(receipt), new LuckyBalloonBoardMessage(box.State)], []));
            }, ct).ConfigureAwait(false);
            await outbox.RegisterSessionExplicitAsync(recipient.Session, opened.Delivery ??
                new([new GameServerNoticeMessage("[8周年幸运气球] 无可用礼盒，或活动、地点及每日开盒上限不允许使用。", GameServerNoticeModes.ChatLine)], []), ct)
                .ConfigureAwait(false);
            return opened.Opened;
        }
        LuckyBalloonResult result;
        if (action.Kind == LuckyBalloonActionKind.Status)
            result = await units.WriteAsync(execution, new("LuckyBalloonStatus", [recipient], Footprint: CommandFootprintMode.None),
                (_, token) => balloons.PlayAsync(recipient.Session, action, at, null, token), ct).ConfigureAwait(false);
        else if (stale)
            result = new(LuckyBalloonOutcome.Duplicate);
        else
            result = await units.WriteAsync(execution, new("LuckyBalloonPlay", [recipient], Footprint: CommandFootprintMode.NonRequest),
                (unit, token) => balloons.PlayAsync(recipient.Session, action, at, unit.Footprint, token), ct).ConfigureAwait(false);
        await outbox.RegisterSessionExplicitAsync(recipient.Session, LuckyBalloonPlayerProjection.Compose(result, openWindow: openWindow), ct)
            .ConfigureAwait(false);
        return LuckyBalloonPlayerProjection.Succeeded(result);
    }
}
