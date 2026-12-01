using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GroundPickup;

internal sealed partial class GameGetItemCommandHandler
{
    private async ValueTask<bool> TryOpenEpicLootAsync(DungeonRunState run, SelectedSessionIdentity actor,
        ushort drop, IReadOnlyList<SelectedSessionIdentity> members, CancellationToken token)
    {
        var opening = epicLoot.TryOpen(run, actor, drop, members);
        switch (opening.Status)
        {
            case EpicLootOpeningStatus.OrdinaryPickup:
                return false;
            case EpicLootOpeningStatus.Opened:
                await BroadcastEpicLootAsync(opening.Members, new EpicLootWindow(opening.ItemId), token).ConfigureAwait(false);
                break;
            default:
                var reason = opening.Status switch
                {
                    EpicLootOpeningStatus.SameDropPending => (byte)0x12,
                    EpicLootOpeningStatus.AnotherDropPending => (byte)0xD9,
                    EpicLootOpeningStatus.Ineligible => (byte)0x01,
                    _ => throw new ArgumentOutOfRangeException(nameof(opening)),
                };
                await outbox.RegisterCmdAsync(actor.ConnectionId, new GetItemResponse(false, reason), token).ConfigureAwait(false);
                break;
        }
        return true;
    }

    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, EpicLootChoiceCommand command, CancellationToken token)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata))
            return false;

        var choice = input.Choice <= 1 && sessions.TryGetInWorld(connection, out var actor)
                     && runs.Find(actor.CharacterId) is { } run
            ? epicLoot.Choose(run, actor, input.Choice == 0, FindRecipients(actor, run.RunId))
            : new EpicLootChoice(false, null);

        await outbox.RegisterCmdAsync(connection, new EpicLootChoiceResponse(choice.Accepted), token).ConfigureAwait(false);
        if (choice.Settlement is { } settlement)
            await SettleEpicLootAsync(context, settlement, token).ConfigureAwait(false);
        return choice.Accepted;
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, EpicLootTick command, CancellationToken token)
    {
        foreach (var runId in epicLoot.PendingRuns())
        {
            var run = runs.Find(runId);
            var settlement = epicLoot.Advance(runId, run, run is null ? [] : CurrentEpicLootMembers(run));
            if (settlement is not null)
                await SettleEpicLootAsync(context, settlement, token).ConfigureAwait(false);
        }
        return true;
    }

    private IReadOnlyList<SelectedSessionIdentity> CurrentEpicLootMembers(DungeonRunState run)
    {
        foreach (var participant in run.Participants)
            if (sessions.TryGetInWorld(participant.CharacterId, out var member)
                && runs.Find(participant.CharacterId)?.RunId == run.RunId)
                return FindRecipients(member, run.RunId);
        return [];
    }

    private async ValueTask SettleEpicLootAsync(CommandExecutionContext context, EpicLootSettlement settlement, CancellationToken token)
    {
        if (settlement.Winner is not { } winner)
        {
            await BroadcastEpicLootAsync(settlement.Members,
                new EpicLootResult(false, settlement.Cancelled ? (byte)1 : (byte)0, settlement.Item.Number), token).ConfigureAwait(false);
            return;
        }

        var notice = settlement.Rolls.Count > 0
            ? await PrepareEpicRollAsync(settlement.Item.ItemId, settlement.Rolls, token).ConfigureAwait(false)
            : null;

        var recipientsOfWrite = TimerRecipientCapture.Capture([winner.Member], onlineUsers);
        var write = await workUnits.WriteResultAsync(context, new("settle-shared-epic", recipientsOfWrite),
            (_, ct) => GrantEpicLootAsync(settlement, winner.Member, ct), token).ConfigureAwait(false);
        var grant = (write as CommandWriteResult<EpicLootGrant>.Returned)?.Value;
        var result = grant?.Inventory is not null
            ? new EpicLootResult(true, winner.Slot, settlement.Item.Number, grant.Slot)
            : new EpicLootResult(false, 1, settlement.Item.Number);
        if (grant?.Inventory is { } inventory)
            await outbox.RegisterNotiAsync(winner.Member.ConnectionId, inventory, token).ConfigureAwait(false);
        await BroadcastEpicLootAsync(settlement.Members, result, token).ConfigureAwait(false);
        if (notice is not null)
            await BroadcastEpicLootAsync(settlement.Members, notice, token).ConfigureAwait(false);
        if (grant?.QuestProgress is { } progress)
            await outbox.RegisterNotiAsync(winner.Member.ConnectionId, progress, token).ConfigureAwait(false);
        logger.LogInformation("Shared epic {ItemId} in {Run} drop {Drop} winner {Character} result {Status}",
            settlement.Item.ItemId, settlement.RunId, settlement.Item.Number, winner.Member.CharacterId, grant?.Status);
    }

    private sealed record EpicLootGrant(GroundPickupStatus Status, ushort Slot = 0, IGameNotiMessage? Inventory = null,
        AcceptedQuestProgressMessage? QuestProgress = null);

    private async ValueTask<EpicLootGrant> GrantEpicLootAsync(EpicLootSettlement settlement, SelectedSessionIdentity winner, CancellationToken token)
    {
        var picked = await floor.PickUpAsync(new(winner.AccountId, winner.CharacterId, settlement.Item.Number,
            settlement.RunId, settlement.RoomVersion), token).ConfigureAwait(false);
        if (picked.Status != GroundPickupStatus.PickedUp || picked.Granted is not { } added)
            return new(picked.Status);

        var item = await added.Container.GetAsync(picked.SlotIndex, token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The awarded epic is missing from its destination slot.");
        var slot = checked((ushort)ItemGrantWireProjection.Index(added, picked.SlotIndex));
        var inventory = GameInventoryDelivery.Notification(new(InventoryContainerType.Main,
            [new InventoryItemState(null, slot, item.Snapshot.ToCore())], clock.GetUtcNow()));
        var progress = picked.QuestProgress is { } snapshot
            ? new AcceptedQuestProgressMessage([.. snapshot.Quests.OrderBy(quest => quest.Slot).Select(quest =>
                new AcceptedQuestProgressState(checked((ushort)quest.QuestId), unchecked((uint)quest.TriggerValue)))])
            : null;
        return new(picked.Status, slot, inventory, progress);
    }

    private async ValueTask<GameServerNoticeMessage> PrepareEpicRollAsync(
        int itemId, IReadOnlyList<EpicLootRoll> rolls, CancellationToken token)
    {
        var name = await items.ItemNameAsync(itemId, token).ConfigureAwait(false)
            ?? itemId.ToString(CultureInfo.InvariantCulture);
        var names = await identities.ReadAsync(rolls.Select(roll => roll.Member.CharacterId).ToArray(), token).ConfigureAwait(false);
        var scores = rolls.Select(roll =>
        {
            var player = names.TryGetValue(roll.Member.CharacterId, out var identity)
                ? Encoding.UTF8.GetString(identity.Name)
                : roll.Member.CharacterId.Value.ToString(CultureInfo.InvariantCulture);
            return $"{player}:{roll.Points.ToString(CultureInfo.InvariantCulture)}点";
        });
        return new($"[Roll] [{name}] {string.Join(' ', scores)}", GameServerNoticeModes.ChatLine);
    }

    private async ValueTask BroadcastEpicLootAsync(IEnumerable<SelectedSessionIdentity> recipients,
        IGameNotiMessage message, CancellationToken token)
    {
        foreach (var member in recipients)
            await outbox.RegisterNotiAsync(member.ConnectionId, message, token).ConfigureAwait(false);
    }
}
