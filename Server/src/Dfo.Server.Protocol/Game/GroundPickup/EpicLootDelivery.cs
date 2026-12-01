using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GroundPickup;

internal sealed class EpicLootCommands(EpicLootDelivery delivery) :
    ICommandHandler<EpicLootChoiceCommand, bool>, ICommandHandler<EpicLootTick, bool>
{
    public ValueTask<bool> HandleAsync(CommandExecutionContext context, EpicLootChoiceCommand command, CancellationToken token) =>
        delivery.ChooseAsync(context, command, token);

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, EpicLootTick command, CancellationToken token)
    {
        await delivery.CheckPendingAsync(context, token).ConfigureAwait(false);
        return true;
    }
}

internal sealed class EpicLootDelivery(
    EpicLootBallots ballots,
    IDungeonRunQueryDomainService runs,
    ISelectedSessionDomainService sessions,
    DungeonPartyRecipients parties,
    ICharacterIdentityQueryDomainService identities,
    IItemCatalogRuleService items,
    IGroundPickupDomainService floor,
    ICommandWorkUnits units,
    SelectedSessionSafety safety,
    IGameCommandOutbox outbox,
    TimeProvider clock,
    ILogger<EpicLootDelivery> logger)
{
    private static readonly TimeSpan VotingTime = TimeSpan.FromSeconds(35);

    internal async ValueTask<bool> TryOpenAsync(
        DungeonRunState run, SelectedSessionIdentity actor, ushort drop, CancellationToken token)
    {
        var item = run.CurrentCellState.FindGroundItem(drop);
        if (!EpicLootBallots.CanRoute(item))
            return false;

        if (ballots.Find(run.RunId) is { } pending)
        {
            if (pending.RoomVersion == run.RoomVersion)
            {
                await outbox.RegisterCmdAsync(actor.ConnectionId,
                    new GetItemResponse(false, pending.Item.Number == drop ? (byte)0x12 : (byte)0xD9),
                    token).ConfigureAwait(false);
                return true;
            }
            ballots.Close(pending);
        }

        var members = Eligible(run, actor);
        if (members.Length < 2)
            return false;
        if (!members.Contains(actor))
        {
            await outbox.RegisterCmdAsync(actor.ConnectionId, new GetItemResponse(false, 0x01), token).ConfigureAwait(false);
            return true;
        }

        var ballot = new EpicLootBallots.Ballot(run.RunId, run.RoomVersion, item!, members, clock.GetUtcNow() + VotingTime);
        ballots.Open(ballot);
        await BroadcastAsync(members, new EpicLootWindow(ballot.Item.ItemId), token).ConfigureAwait(false);
        return true;
    }

    internal async ValueTask<bool> ChooseAsync(
        CommandExecutionContext context, EpicLootChoiceCommand command, CancellationToken token)
    {
        var connection = command.Dispatch.Connection.ConnectionId;
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata))
            return false;
        if (input.Choice > 1 || !sessions.TryGetInWorld(connection, out var actor)
            || runs.Find(actor.CharacterId) is not { } run
            || ballots.Find(run.RunId) is not { } ballot || !ballot.Members.Contains(actor))
            return await AcknowledgeAsync(false).ConfigureAwait(false);

        var recipients = Current(ballot, run);
        if (!CanSettle(ballot, run, recipients) || clock.GetUtcNow() >= ballot.Deadline)
        {
            await AcknowledgeAsync(false).ConfigureAwait(false);
            await CheckAsync(context, ballot, run, recipients, token).ConfigureAwait(false);
            return false;
        }

        if (!await AcknowledgeAsync(ballot.TryVote(actor, input.Choice == 0)).ConfigureAwait(false))
            return false;
        if (ballot.Complete)
            await SettleAsync(context, ballot, run, recipients, token).ConfigureAwait(false);
        return true;

        async ValueTask<bool> AcknowledgeAsync(bool accepted)
        {
            await outbox.RegisterCmdAsync(connection, new EpicLootChoiceResponse(accepted), token).ConfigureAwait(false);
            return accepted;
        }
    }

    internal async ValueTask CheckPendingAsync(CommandExecutionContext context, CancellationToken token)
    {
        foreach (var ballot in ballots.Snapshot())
        {
            var run = runs.Find(ballot.RunId);
            if (run is null || run.RoomVersion != ballot.RoomVersion)
            {
                ballots.Close(ballot);
                continue;
            }
            await CheckAsync(context, ballot, run, Current(ballot, run), token).ConfigureAwait(false);
        }
    }

    private async ValueTask CheckAsync(CommandExecutionContext context, EpicLootBallots.Ballot ballot,
        DungeonRunState run, SelectedSessionIdentity[] recipients, CancellationToken token)
    {
        if (!CanSettle(ballot, run, recipients))
        {
            ballots.Close(ballot);
            await BroadcastAsync(recipients, new EpicLootResult(false, 1, ballot.Item.Number), token).ConfigureAwait(false);
        }
        else if (clock.GetUtcNow() >= ballot.Deadline)
        {
            await SettleAsync(context, ballot, run, recipients, token).ConfigureAwait(false);
        }
    }

    private SelectedSessionIdentity[] Current(EpicLootBallots.Ballot ballot, DungeonRunState run)
    {
        if (run.RoomVersion != ballot.RoomVersion)
            return [];
        var anchor = ballot.Members.FirstOrDefault(member => sessions.IsInWorld(member)
            && runs.Find(member.CharacterId)?.RunId == run.RunId);
        return anchor is null ? [] : parties.Find(anchor, run.RunId).Where(ballot.Members.Contains).ToArray();
    }

    private static bool CanSettle(EpicLootBallots.Ballot ballot, DungeonRunState run,
        SelectedSessionIdentity[] recipients) =>
        recipients.Length == ballot.Members.Count
        && run.CurrentCellState.FindGroundItem(ballot.Item.Number) == ballot.Item
        && recipients.All(member => IsEligible(run, member));

    private SelectedSessionIdentity[] Eligible(DungeonRunState run, SelectedSessionIdentity actor) =>
        parties.Find(actor, run.RunId).Where(member => IsEligible(run, member)).ToArray();

    private static bool IsEligible(DungeonRunState run, SelectedSessionIdentity member) =>
        run.ReadyParticipants.Contains(member.CharacterId) && !run.DeadParticipants.Contains(member.CharacterId);

    private async ValueTask SettleAsync(CommandExecutionContext context, EpicLootBallots.Ballot ballot,
        DungeonRunState run, SelectedSessionIdentity[] recipients, CancellationToken token)
    {
        ballots.Close(ballot);
        var rolls = ballot.Draw();
        if (rolls.Count == 0)
        {
            await BroadcastAsync(recipients, new EpicLootResult(false, 0, ballot.Item.Number), token).ConfigureAwait(false);
            return;
        }

        var winner = rolls.MaxBy(roll => roll.Points)!.Member;
        var winnerSlot = run.Participants.Single(member => member.CharacterId == winner.CharacterId).Slot;
        var notice = rolls.Count > 1
            ? await PrepareRollAsync(ballot.Item.ItemId, rolls, token).ConfigureAwait(false)
            : null;

        var recipient = safety.Capture(winner, null);
        var write = await units.WriteResultAsync(context, new("settle-shared-epic", [recipient]),
            (_, ct) => GrantAsync(ballot, winner, ct), token).ConfigureAwait(false);
        var grant = (write as CommandWriteResult<Grant>.Returned)?.Value;
        var result = grant?.Inventory is not null
            ? new EpicLootResult(true, winnerSlot, ballot.Item.Number, grant.Slot)
            : new EpicLootResult(false, 1, ballot.Item.Number);
        if (grant?.Inventory is { } inventory)
            await outbox.RegisterNotiAsync(winner.ConnectionId, inventory, token).ConfigureAwait(false);
        await BroadcastAsync(recipients, result, token).ConfigureAwait(false);
        if (notice is not null)
            await BroadcastAsync(recipients, notice, token).ConfigureAwait(false);
        if (grant?.QuestProgress is { } progress)
            await outbox.RegisterNotiAsync(winner.ConnectionId, progress, token).ConfigureAwait(false);
        logger.LogInformation("Shared epic {ItemId} in {Run} drop {Drop} winner {Character} result {Status}",
            ballot.Item.ItemId, ballot.RunId, ballot.Item.Number, winner.CharacterId, grant?.Status);
    }

    private sealed record Grant(GroundPickupStatus Status, ushort Slot = 0, IGameNotiMessage? Inventory = null,
        AcceptedQuestProgressMessage? QuestProgress = null);

    private async ValueTask<Grant> GrantAsync(EpicLootBallots.Ballot ballot, SelectedSessionIdentity winner, CancellationToken token)
    {
        var picked = await floor.PickUpAsync(new(winner.AccountId, winner.CharacterId, ballot.Item.Number,
            ballot.RunId, ballot.RoomVersion), token).ConfigureAwait(false);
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

    private async ValueTask<GameServerNoticeMessage> PrepareRollAsync(
        int itemId, IReadOnlyList<EpicLootBallots.Roll> rolls, CancellationToken token)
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

    private async ValueTask BroadcastAsync(IEnumerable<SelectedSessionIdentity> recipients,
        IGameNotiMessage message, CancellationToken token)
    {
        foreach (var member in recipients)
            await outbox.RegisterNotiAsync(member.ConnectionId, message, token).ConfigureAwait(false);
    }
}
