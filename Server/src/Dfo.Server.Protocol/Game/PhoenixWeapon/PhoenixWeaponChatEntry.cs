using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal sealed class PhoenixWeaponChatEntry(IPhoenixWeaponDomainService activity, ICommandWorkUnits units,
    IGameCommandOutbox outbox, TimeProvider clock)
    : IChatCommandParticipant
{
    public string Command => "!phoenix";
    public ChatCommandStage Stage => ChatCommandStage.AfterChecks;

    public async ValueTask<bool?> HandleAsync(ChatCommandLine line, CancellationToken ct) =>
        await TryHandleAsync(line.Execution, line.Recipient, line.Request.Text, ct).ConfigureAwait(false) ? true : null;

    public async ValueTask<bool> TryHandleAsync(CommandExecutionContext execution, SelectedSessionRecipient recipient,
        ReadOnlyMemory<byte> input, CancellationToken ct)
    {
        if (!input.Span.SequenceEqual("!phoenix"u8) && !input.Span.StartsWith("!phoenix "u8)) return false;
        var text = Encoding.ASCII.GetString(input.Span).TrimEnd(' ');
        byte target = 0;
        var action = text switch
        {
            "!phoenix" or "!phoenix short" or "!phoenix katana" => PhoenixWeaponAction.Status,
            _ when text.StartsWith("!phoenix upgrade ", StringComparison.Ordinal)
                && byte.TryParse(text.AsSpan("!phoenix upgrade ".Length), out target) => PhoenixWeaponAction.Reinforce,
            "!phoenix permanent" => PhoenixWeaponAction.MakePermanent,
            "!phoenix exchange" => PhoenixWeaponAction.Exchange,
            _ => (PhoenixWeaponAction?)null,
        };
        var now = clock.GetUtcNow();
        var work = new CommandWorkUnitDeclaration("PhoenixWeapon", [recipient]);
        var result = action switch
        {
            null => new PhoenixWeaponResult("用法：!phoenix [upgrade 数值|permanent|exchange]"),
            PhoenixWeaponAction.Status => await units.ReadOnlyAsync(execution, work,
                token => activity.ActAsync(recipient.Session, action.Value, now, token), ct).ConfigureAwait(false),
            _ => await units.WriteAsync(execution, work,
                (_, token) => activity.ActAsync(recipient.Session, action.Value, now, token, target), ct).ConfigureAwait(false),
        };
        List<IGameServerMessage> messages = [];
        if (result.Slot is { } slot)
        {
            var game = A21InventoryLayout.ToGameSlot(slot);
            if (result.ClearSlot) messages.Add(GameInventoryDelivery.ClearedSlotNotification(game.Space, game.Index, now));
            if (result.Item is { } item)
                messages.Add(GameInventoryDelivery.Notification(new CommittedInventoryUpdateState(game.Space,
                    [new InventoryItemState(null, game.Index, item.ToCore())], now)));
        }
        messages.Add(new GameServerNoticeMessage(result.Text, GameServerNoticeModes.ChatLine));
        await outbox.RegisterSessionExplicitAsync(recipient.Session, new(messages, []), ct).ConfigureAwait(false);
        return true;
    }
}
