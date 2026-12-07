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
    private const string Help = "!deco 查看进度　!deco daily 领材料　右键使用，或输入 !deco use 当前阶段。";

    public static bool Handles(byte[] text) => text.AsSpan().SequenceEqual("!deco"u8) || text.AsSpan().StartsWith("!deco "u8);

    public async ValueTask HandleAsync(CommandExecutionContext context, SelectedSessionRecipient player, byte[] text, CancellationToken ct)
    {
        var words = Encoding.ASCII.GetString(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var work = new CommandWorkUnitDeclaration("seria-decoration-chat", [player]);
        var result = words switch
        {
            ["!deco"] => await units.ReadOnlyAsync(context, work, token => decoration.ViewAsync(player.Session, token), ct).ConfigureAwait(false),
            ["!deco", "daily"] => await units.WriteAsync(context, work,
                (_, token) => decoration.ClaimAsync(player.Session, token), ct).ConfigureAwait(false),
            ["!deco", "use", var current] when int.TryParse(current, NumberStyles.None, CultureInfo.InvariantCulture, out var stage) =>
                await units.WriteAsync(context, work,
                    (_, token) => decoration.DecorateAsync(player.Session, null, stage, token), ct).ConfigureAwait(false),
            _ => null,
        };
        var frames = result is null ? [Notice(Help)] : Project(result, clock.GetUtcNow());
        await outbox.RegisterExplicitAsync(player.Session.ConnectionId, new(frames, []), ct).ConfigureAwait(false);
    }

    internal static IReadOnlyList<IGameServerMessage> Project(SeriaDecorationResult result, DateTimeOffset at)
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
        frames.Add(Notice(result.Outcome switch
        {
            SeriaDecorationOutcome.Viewed => $"赛丽亚房间装饰 {result.Stage}/9。{Help}",
            SeriaDecorationOutcome.Closed => "赛丽亚房间装饰活动未开放。",
            SeriaDecorationOutcome.WrongRoom => "请在赛丽亚房间参加装饰活动。",
            SeriaDecorationOutcome.AlreadyClaimed => "本角色今日的装饰材料已发放。",
            SeriaDecorationOutcome.AllMaterialsIssued => "本角色本期的装饰材料已全部发放。",
            SeriaDecorationOutcome.Mailed => $"装饰材料 ×{result.MaterialCount} 已寄出，请到邮箱领取。",
            SeriaDecorationOutcome.MissingMaterial => "本期材料不足，请领取今日材料并检查背包。",
            SeriaDecorationOutcome.StaleStage => $"当前阶段是 {result.Stage}/9，请用当前阶段重新确认。",
            SeriaDecorationOutcome.Complete => "本角色本期的房间装饰已完成。",
            SeriaDecorationOutcome.Decorated when result.RewardGold > 0 => $"房间装饰 {result.Stage}/9，完工奖励 {result.RewardGold} 金币已寄出。",
            _ => $"房间装饰 {result.Stage}/9。",
        }));
        return frames;
    }

    private static GameServerNoticeMessage Notice(string text) => new(text, GameServerNoticeModes.ChatLine);
}
