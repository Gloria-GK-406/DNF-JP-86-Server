using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.PhantomAnvil;

/// <summary>The candidate's player entrance through the existing area chat and system line frames.</summary>
internal sealed class PhantomAnvilChat(IPhantomAnvilDomainService anvil, ICommandWorkUnits units, IGameCommandOutbox outbox,
    TimeProvider clock)
    : IChatCommandParticipant
{
    public string Command => Prefix;
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct)
    {
        if (!Handles(line.Request)) return null;
        await HandleAsync(line.Execution, line.Recipient, line.Request.Text, ct).ConfigureAwait(false);
        return true;
    }

    private const string Prefix = "!anvil";
    private const string Help = "幻影铁砧　!anvil 查看　!anvil weapon 编号 领武器　!anvil daily 领锤　!anvil up 当前强化级 确认";

    public bool Handles(SendChatRequest request) => anvil.Enabled && (request.Text.AsSpan().SequenceEqual("!anvil"u8)
        || request.Text.AsSpan().StartsWith("!anvil "u8));

    public async ValueTask HandleAsync(CommandExecutionContext execution, SelectedSessionRecipient player, byte[] text, CancellationToken ct)
    {
        var words = Encoding.ASCII.GetString(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var number = words.Length == 3 && int.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : -1;
        PhantomAnvilAction? action = words switch
        {
            [Prefix] => PhantomAnvilAction.View,
            [Prefix, "daily"] => PhantomAnvilAction.Daily,
            [Prefix, "weapon", _] when number > 0 => PhantomAnvilAction.Weapon,
            [Prefix, "up", _] when number is >= 0 and <= 20 => PhantomAnvilAction.Upgrade,
            _ => null,
        };
        var frames = new List<IGameServerMessage>();
        if (action is { } requested)
        {
            var result = await units.WriteAsync(execution, new("phantom-anvil", [player]),
                (_, token) => anvil.UseAsync(player.Session, requested, number, token), ct);
            var at = clock.GetUtcNow();
            if (result.Debits is { } debits)
            {
                foreach (var debit in debits)
                {
                    var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
                    frames.Add(debit.Remaining is { } remaining ? Update(slot, remaining, at)
                        : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
                }
            }
            if (result.EquipmentSlot is { } equipmentSlot && result.Equipment is { } item)
                frames.Add(Update(A21InventoryLayout.ToGameSlot(equipmentSlot), item.ToCore(), at));
            frames.Add(new GameServerNoticeMessage(Describe(result), GameServerNoticeModes.ChatLine));
        }
        else frames.Add(new GameServerNoticeMessage(Help, GameServerNoticeModes.ChatLine));
        await outbox.RegisterExplicitAsync(player.Session.ConnectionId, new(frames, []), ct);
    }

    private static IGameServerMessage Update(GameSlot slot, InventoryItemCoreState value, DateTimeOffset at) =>
        GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(slot.Space,
            [new InventoryItemState(null, slot.Index, value)], at));

    private static string Describe(PhantomAnvilResult result) => result.Outcome switch
    {
        PhantomAnvilOutcome.Closed => "幻影铁砧未开放。",
        PhantomAnvilOutcome.NotInTown => "请回城使用幻影铁砧。",
        PhantomAnvilOutcome.ChooseWeapon when result.WeaponChoices is { Count: > 0 } choices =>
            $"幻影铁砧　{string.Join("　", choices.Select((id, index) => $"{index + 1}={id}"))}。!anvil weapon 编号 领武器，!anvil daily 领锤。",
        PhantomAnvilOutcome.ChooseWeapon => "当前职业没有可领取的幻影武器。",
        PhantomAnvilOutcome.WeaponGranted => "幻影武器已寄出。领取后输入 !anvil 查看强化报价。",
        PhantomAnvilOutcome.DailyGranted => $"今日的 {result.Mailed!.Count} 个幻影之锤已寄出。",
        PhantomAnvilOutcome.AlreadyClaimed => "该奖励已领取。",
        PhantomAnvilOutcome.WeaponUnavailable => "请将本期领取的幻影武器取到当前角色背包或穿戴后重试。",
        PhantomAnvilOutcome.WeaponLocked => "当前幻影武器无法强化，请检查锁定、封装或增幅状态。",
        PhantomAnvilOutcome.Maximum => $"幻影武器 +{result.Level} 已达上限。",
        PhantomAnvilOutcome.Quote => $"幻影铁砧 +{result.Level} → +{result.Level + 1}，需锤 {result.Cost}，持有 {result.Hammers}"
            + (result.Level < 9 ? $"，成功率 {(100_000 - result.FailureWeight) / 1000.0:0.###}%" : "")
            + $"。确认请输入 !anvil up {result.Level}。",
        PhantomAnvilOutcome.StaleQuote => $"幻影武器现在是 +{result.Level}，请重新查看报价。",
        PhantomAnvilOutcome.InsufficientHammers => $"需要 {result.Cost} 个幻影之锤，当前可用 {result.Hammers} 个。",
        PhantomAnvilOutcome.Succeeded => $"幻影强化成功，当前 +{result.Level}。" + Reward(result),
        PhantomAnvilOutcome.Failed => "幻影强化失败，武器保留并回到 +0。" + Reward(result),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };

    private static string Reward(PhantomAnvilResult result) =>
        result.Mailed is { } reward ? $"奖励 {reward.ItemId} × {reward.Count} 已寄出。" : "";
}

internal static class PhantomAnvilSlice
{
    internal static void AddPhantomAnvilSlice(this IServiceCollection services) => services.AddChatCommand<PhantomAnvilChat>();
}
