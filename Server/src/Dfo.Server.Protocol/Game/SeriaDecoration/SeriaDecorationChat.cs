using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal sealed class SeriaDecorationChat(ISeriaDecorationDomainService decoration, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider clock)
{
    private const string Help = "每天登录后到邮箱领材料。右键使用，或输入 !deco use 当前阶段。";

    public static bool Handles(byte[] text) => text.AsSpan().SequenceEqual("!deco"u8) || text.AsSpan().StartsWith("!deco "u8);

    public async ValueTask HandleAsync(CommandExecutionContext context, SelectedSessionRecipient player, byte[] text, CancellationToken ct)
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
        var frames = result is null ? [] : ProjectState(result, clock.GetUtcNow());
        if (Reply(result) is { } reply)
            frames.Add(Notice(reply));
        await outbox.RegisterExplicitAsync(player.Session.ConnectionId, new(frames, []), ct).ConfigureAwait(false);
    }

    internal static List<IGameServerMessage> ProjectState(SeriaDecorationResult result, DateTimeOffset at)
    {
        var frames = new List<IGameServerMessage>();
        if (result.Debit is { } debit)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space,
                    [new InventoryItemState(null, slot.Index, remaining)], at))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
        }
        if (result.Outcome is SeriaDecorationOutcome.Viewed or SeriaDecorationOutcome.Decorated)
            frames.Add(new SeriaDecorationStage(checked((ushort)result.Stage)));
        return frames;
    }

    private static string? Reply(SeriaDecorationResult? result) =>
        result switch
        {
            { Outcome: SeriaDecorationOutcome.Viewed, Stage: var stage, StageLimit: var limit } => $"赛丽亚房间装饰 {stage}/{limit}。{Help}",
            { Outcome: SeriaDecorationOutcome.Closed } => "赛丽亚房间装饰活动未开放。",
            { Outcome: SeriaDecorationOutcome.WrongRoom } => "请在赛丽亚房间参加装饰活动。",
            { Outcome: SeriaDecorationOutcome.MissingMaterial } => "本期材料不足，请查看登录时收到的材料邮件。",
            { Outcome: SeriaDecorationOutcome.StaleStage, Stage: var stage, StageLimit: var limit } => $"当前阶段是 {stage}/{limit}，请用当前阶段重新确认。",
            { Outcome: SeriaDecorationOutcome.Complete } => "本角色本期的房间装饰已完成。",
            { Outcome: SeriaDecorationOutcome.RewardUnavailable } => "当前职业的完工奖励不可用，装饰材料已保留。",
            { Outcome: SeriaDecorationOutcome.Decorated } => null,
            _ => Help,
        };

    private static GameServerNoticeMessage Notice(string text) => new(text, GameServerNoticeModes.ChatLine);
}
