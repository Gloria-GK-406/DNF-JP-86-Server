using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal sealed class SeriaDecorationChat(ISeriaDecorationDomainService decoration, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider clock) : IChatCommandParticipant
{
    public string Command => "!deco";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        IsSeriaDecorationLine(line.Request.Text)
            ? await HandleSeriaDecorationAsync(line.Execution, line.Recipient, line.Request.Text, ct).ConfigureAwait(false)
            : null;

    private const string SeriaDecorationHelp = "每天登录后到邮箱领材料。右键使用，或输入 !deco use 当前阶段。";

    private static bool IsSeriaDecorationLine(ReadOnlySpan<byte> text) =>
        text.SequenceEqual("!deco"u8) || text.StartsWith("!deco "u8);

    private async ValueTask<bool> HandleSeriaDecorationAsync(CommandExecutionContext context, SelectedSessionRecipient player,
        byte[] text, CancellationToken ct)
    {
        var words = Encoding.ASCII.GetString(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var work = new CommandWorkUnitDeclaration("seria-decoration-chat", [player]);
        var result = words switch
        {
            ["!deco"] => await units.ReadOnlyAsync(context, work, token => decoration.ViewAsync(player.Session, token), ct).ConfigureAwait(false),
            ["!deco", "use", var current] when int.TryParse(current, NumberStyles.None, CultureInfo.InvariantCulture, out var stage) =>
                await units.WriteAsync(context, work,
                    (_, token) => decoration.DecorateAsync(player.Session, null, stage, token), ct).ConfigureAwait(false),
            _ => null,
        };
        var frames = result is null ? [] : SeriaDecorationProjection.Messages(result, clock.GetUtcNow());
        if (SeriaDecorationReply(result) is { } reply)
            frames.Add(new GameServerNoticeMessage(reply, GameServerNoticeModes.ChatLine));
        await outbox.RegisterExplicitAsync(player.Session.ConnectionId, new(frames, []), ct).ConfigureAwait(false);
        return true;
    }

    private static string? SeriaDecorationReply(SeriaDecorationResult? result) =>
        result switch
        {
            { Outcome: SeriaDecorationOutcome.Viewed, Stage: var stage, StageLimit: var limit } => $"赛丽亚房间装饰 {stage}/{limit}。{SeriaDecorationHelp}",
            { Outcome: SeriaDecorationOutcome.Closed } => "赛丽亚房间装饰活动未开放。",
            { Outcome: SeriaDecorationOutcome.WrongRoom } => "请在赛丽亚房间参加装饰活动。",
            { Outcome: SeriaDecorationOutcome.MissingMaterial } => "本期材料不足，请查看登录时收到的材料邮件。",
            { Outcome: SeriaDecorationOutcome.StaleStage, Stage: var stage, StageLimit: var limit } => $"当前阶段是 {stage}/{limit}，请用当前阶段重新确认。",
            { Outcome: SeriaDecorationOutcome.Complete } => "本角色本期的房间装饰已完成。",
            { Outcome: SeriaDecorationOutcome.RewardUnavailable } => "当前职业的完工奖励不可用，装饰材料已保留。",
            { Outcome: SeriaDecorationOutcome.Decorated } => null,
            _ => SeriaDecorationHelp,
        };
}
