using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Settlement;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Bingo;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Fatigue;
using Dfo.Server.Protocol.Game.Snorkeling;
using Dfo.Server.Protocol.Game.GuessNumber;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.QuestClearCoupon;

public sealed record GameQuestClearCouponCommand(NetworkDispatchContext Dispatch, QuestClearCouponRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
public sealed class GameQuestClearCouponCommandHandler(
    ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService onlineUsers,
    IBusinessInventorySlotDomainService slots, IEntryAllowanceItemDomainService entryAllowances,
    IOpeningInventoryDomainService inventory, IFatiguePotionDomainService potions,
    IQuestClearCouponSettlementDomainService coupons, ICharacterFatigueDomainService fatigue,
    ISelectedCharacterCurrentViewDomainService currentViews, ICharacterDomainService characters,
    ICharacterQuestLogDomainService questLogs, IQuestOfferRefreshDomainService offers,
    IItemUsageDomainService usage, TimeProvider clock,
    ICommandWorkUnits units, ICommandProjections projections, IGameCommandOutbox outbox,
    ILogger<GameQuestClearCouponCommandHandler> logger, IMirrorAradQuestDomainService mirror,
    ILostLandConsumableDomainService lostLandItems, IItemUseEffectDomainService itemUseEffects,
    IAuraSkinSlotDomainService auraSlots, IStoryBookDomainService storyBooks,
    IBeanstalkDomainService beanstalk, ILuckyBalloonDomainService luckyBalloon, IGrowthEquipmentDomainService growthEquipment,
    ISnorkelingDomainService snorkeling, IGuessNumberDomainService guessNumber, IJewelryBattleDomainService jewelryBattle,
    IBingoNativeDomainService bingo)
    : ICommandHandler<GameQuestClearCouponCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameQuestClearCouponCommand command, CancellationToken ct)
    {
        var request = context.Request ?? throw new InvalidOperationException("Stackable action requires its explicit request.");
        var message = command.Input;
        var connection = command.Dispatch.Connection.ConnectionId;
        // A21 action 101 uses the legacy Reserved2/3 fields for its current maze-cell X/Y.
        var complete = message.Complete && message.SourceSlot >= 0 && message.Container == 0 && message.Reserved1 == 0
            && message.Action <= byte.MaxValue
            && (message.Action switch
            {
                101 => message.Reserved2 <= 9 && message.Reserved3 <= 9,
                QuestClearCouponRequest.GrowthWeaponDurationAction => message.Reserved2 == 0 && message.Reserved3 is >= 3 and <= 351,
                QuestClearCouponRequest.StoryBookAction => message.Reserved2 is > 0 and < 30_000 && message.Reserved3 == 0,
                _ => message.Reserved2 == 0 && message.Reserved3 == 0,
            });
        if (!complete) { await RefuseAsync(connection, message, true, ct).ConfigureAwait(false); return false; }
        var session = sessions.FindByConnection(connection);
        if (session is null || request is CommandRequestContext.ProtocolEffectRejected
            || !onlineUsers.TryGetByConnection(connection, out var online) || online is null)
        { await RefuseAsync(connection, message, false, ct).ConfigureAwait(false); return false; }
        if (!sessions.IsInWorld(session)) return false;
        if (request is not CommandRequestContext.ProtocolEffectSelected selected || selected.Recipient.Session != session)
            throw new InvalidOperationException("Stackable action requires its originally selected actor.");

        Branch branch;
        int? sourceItemId = null;
        try
        {
            var slot = OpeningWireSlots.FromMain(message.SourceSlot);
            var source = await slots.Get(session.CharacterId, slot).Container.GetAsync(slot.Index, ct).ConfigureAwait(false);
            sourceItemId = source?.ItemId;
            branch = source is not null && entryAllowances.IsEpicRoadTicket(source.ItemId) ? Branch.EpicRoad : message.Action switch
            {
                QuestClearCouponRequest.StoryBookAction => Branch.StoryBook,
                QuestClearCouponRequest.GrowthWeaponDurationAction => Branch.GrowthWeaponDuration,
                QuestClearCouponRequest.GuessNumberDigitAction => Branch.GuessNumberDigit,
                QuestClearCouponRequest.LuckyStarAction => Branch.LuckyStar,
                QuestClearCouponRequest.RandomFatiguePotionAction => Branch.Fatigue,
                QuestClearCouponRequest.AuraSkinSlotAction => Branch.AuraSkinSlot,
                QuestClearCouponRequest.ListedQuestClearAction => Branch.ListedTicket,
                QuestClearCouponRequest.BeanstalkStackableAction when source is not null && jewelryBattle.SupportsFragmentUse(source.ItemId)
                    => Branch.MaterialCompound,
                QuestClearCouponRequest.BeanstalkStackableAction => Branch.Beanstalk,
                QuestClearCouponRequest.GuildDungeonExtensionAction => Branch.GuildDungeonExtension,
                QuestClearCouponRequest.LuckyBalloonBoxAction => Branch.LuckyBalloonBox,
                QuestClearCouponRequest.BingoBoxAction => Branch.BingoBox,
                QuestClearCouponRequest.DimensionEntryAction => Branch.DimensionEntry,
                QuestClearCouponRequest.SnorkelingChanceAction or QuestClearCouponRequest.SnorkelingUpgradeAction => Branch.Snorkeling,
                _ => source is not null && message.Action is 99 or 101 && await lostLandItems.SupportsAsync(source.ItemId, ct).ConfigureAwait(false) ? Branch.LostLand
                    : source is not null && entryAllowances.Supports(source.ItemId) ? Branch.Entry
                    : message.IsFatiguePotion ? Branch.Fatigue : Branch.Coupon,
            };
        }
        catch (Exception failure) when (CanRefuse(failure))
        {
            logger.LogWarning(failure, "Could not resolve stackable action character={CharacterId} slot={Slot} item={ItemId} action={Action}",
                session.CharacterId, message.SourceSlot, sourceItemId, message.Action);
            await RefuseAsync(connection, message, false, ct).ConfigureAwait(false); return false;
        }
        if (branch is not (Branch.LostLand or Branch.StoryBook or Branch.GrowthWeaponDuration) && (message.Reserved2 != 0 || message.Reserved3 != 0)
            || branch == Branch.Coupon && !message.IsSupported)
        {
            logger.LogInformation("Unsupported stackable action character={CharacterId} slot={Slot} item={ItemId} action={Action}",
                session.CharacterId, message.SourceSlot, sourceItemId, message.Action);
            await RefuseAsync(connection, message, true, ct).ConfigureAwait(false);
            return false;
        }

        var outcome = await units.WriteResultAsync(context,
            new("QuestClearCoupon." + branch, [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                var footprint = unit.Footprint;
                try
                {
                    var slot = OpeningWireSlots.FromMain(message.SourceSlot);
                    if (branch == Branch.GrowthWeaponDuration)
                    {
                        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
                        var target = OpeningWireSlots.FromMain((int)message.Reserved3);
                        return new ActionOutcome(await growthEquipment.UsePermanentCouponAsync(session, slot, target,
                            clock.GetUtcNow(), token).ConfigureAwait(false), null, null);
                    }
                    if (branch == Branch.BingoBox)
                    {
                        var source = await inventory.SourceAsync(session, slot, clock.GetUtcNow(), token).ConfigureAwait(false);
                        var used = await bingo.TryOpenBoxAsync(session, slot, source, footprint, token).ConfigureAwait(false);
                        if (used?.BingoNative is not { Inventory: { } bingoReceipt } opened)
                            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Native Bingo cube use was rejected.");
                        return new ActionOutcome(bingoReceipt, null, null, BingoBox: opened);
                    }
                    if (branch == Branch.LuckyBalloonBox)
                    {
                        var now = clock.GetUtcNow();
                        var source = await inventory.SourceAsync(session, slot, now, token).ConfigureAwait(false);
                        var used = await luckyBalloon.TryOpenBoxAsync(session, slot, source, footprint, token).ConfigureAwait(false);
                        if (used is not { LuckyBalloon: { } box, OpeningReceipt: { } boxReceipt })
                            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, $"Lucky Balloon box rejected: {used?.Status}.");
                        return new ActionOutcome(boxReceipt, null, null, BalloonBox: box);
                    }
                    if (branch == Branch.Beanstalk)
                    {
                        var beanstalkUse = await beanstalk.UseStackableAsync(session, slot, clock.GetUtcNow(), footprint, token)
                            .ConfigureAwait(false);
                        return beanstalkUse switch
                        {
                            BeanstalkStackableResult.Crafted crafted => new ActionOutcome(crafted.Inventory, null, null),
                            BeanstalkStackableResult.Cultivated cultivated => new ActionOutcome(null, null, null, Beanstalk: cultivated.Feed),
                            _ => throw new InvalidOperationException("Unknown Beanstalk stackable result."),
                        };
                    }
                    if (branch == Branch.MaterialCompound)
                        return new ActionOutcome(await jewelryBattle.UseFragmentAsync(session, slot, clock.GetUtcNow(),
                            footprint, token).ConfigureAwait(false), null, null);
                    if (branch == Branch.Snorkeling)
                        return new ActionOutcome(await snorkeling.UseTicketAsync(session, slot,
                            message.Action == QuestClearCouponRequest.SnorkelingUpgradeAction, clock.GetUtcNow(), footprint, token)
                            .ConfigureAwait(false), null, null);
                    if (branch == Branch.StoryBook)
                        return new ActionOutcome(null, null, null, StoryBook: await storyBooks.PrepareAsync(
                            session, slot, (int)message.Reserved2, clock.GetUtcNow(), token).ConfigureAwait(false));
                    if (branch == Branch.GuessNumberDigit)
                    {
                        var used = await guessNumber.UseDigitAsync(session, slot, clock.GetUtcNow(), footprint, token)
                            .ConfigureAwait(false);
                        return new ActionOutcome(used.Inventory, null, null, GuessNumber: used);
                    }
                    if (branch == Branch.LostLand)
                    {
                        var used = await lostLandItems.UseAsync(session, slot,
                            message.Action == 101 ? LostLandConsumableKind.Teleport : LostLandConsumableKind.Transformation,
                            message.Action == 101 ? new MazeCell((byte)message.Reserved2, (byte)message.Reserved3) : null,
                            footprint, token).ConfigureAwait(false);
                        return new ActionOutcome(used.Inventory, null, null, used.Movement);
                    }
                    if (branch == Branch.EpicRoad)
                        return new ActionOutcome(await entryAllowances.UseEpicRoadTicketAsync(session, slot,
                            clock.GetUtcNow(), footprint, token).ConfigureAwait(false), null, null);
                    if (branch == Branch.DimensionEntry)
                        return new ActionOutcome(await entryAllowances.UseDimensionTicketAsync(session, slot,
                            clock.GetUtcNow(), footprint, token).ConfigureAwait(false), null, null);
                    if (branch == Branch.Entry)
                    {
                        var source = await inventory.SourceAsync(session, slot, clock.GetUtcNow(), token).ConfigureAwait(false);
                        var used = await entryAllowances.TryUseAsync(session, slot, source, footprint, token).ConfigureAwait(false);
                        return new ActionOutcome(used?.OpeningReceipt ?? throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Not a usable Heras entry coupon."), null, null);
                    }
                    if (branch == Branch.Fatigue)
                    {
                        var kind = message.Action == QuestClearCouponRequest.RandomFatiguePotionAction
                            ? FatiguePotionKind.Random : FatiguePotionKind.Fixed;
                        return new ActionOutcome(await potions.UseAsync(session, slot, clock.GetUtcNow(), footprint, token, kind)
                            .ConfigureAwait(false), null, null);
                    }
                    if (branch == Branch.LuckyStar)
                        return new ActionOutcome(await itemUseEffects.UseLuckyStarActionAsync(session, slot,
                            clock.GetUtcNow(), footprint, token).ConfigureAwait(false), null, null);
                    if (branch == Branch.GuildDungeonExtension)
                        return new ActionOutcome(await itemUseEffects.UseGuildDungeonExtensionActionAsync(session, slot,
                            clock.GetUtcNow(), footprint, token).ConfigureAwait(false), null, null);
                    if (branch == Branch.AuraSkinSlot)
                    {
                        var opened = await auraSlots.OpenWithActionTicketAsync(session, slot, clock.GetUtcNow(), footprint, token)
                            .ConfigureAwait(false);
                        return new ActionOutcome(opened.Inventory
                            ?? throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Aura skin slot is already open."), null, null);
                    }
                    var at = clock.GetUtcNow();
                    var result = branch == Branch.ListedTicket
                        ? await coupons.UseListedTicketAsync(session, slot, at, footprint, token).ConfigureAwait(false)
                        : await coupons.UseAsync(session, slot, at, footprint, token).ConfigureAwait(false);
                    return new ActionOutcome(result.Inventory, result, null);
                }
                catch (Exception failure) when (CanRefuse(failure))
                {
                    unit.RequireRollback(failure);
                    return new ActionOutcome(null, null, failure);
                }
            }, ct).ConfigureAwait(false);
        var action = outcome switch
        {
            CommandWriteResult<ActionOutcome>.Returned returned => returned.Value,
            CommandWriteResult<ActionOutcome>.CommitRolledBack rollback => new ActionOutcome(null, null, rollback.Cause),
            _ => throw new InvalidOperationException("Stackable action returned no outcome."),
        };
        if (action.Failure is { } actionFailure)
        {
            if (actionFailure is OpeningRejectedException refusal)
                logger.LogInformation("Stackable action refused character={CharacterId} slot={Slot} item={ItemId} action={Action} branch={Branch} reason={Reason}: {Detail}",
                    session.CharacterId, message.SourceSlot, sourceItemId, message.Action, branch, refusal.Reason, refusal.Message);
            else
                logger.LogError(actionFailure, "Stackable action failed character={CharacterId} slot={Slot} item={ItemId} action={Action} branch={Branch}",
                    session.CharacterId, message.SourceSlot, sourceItemId, message.Action, branch);
            var error = branch is Branch.Beanstalk or Branch.MaterialCompound
                && actionFailure is OpeningRejectedException { Reason: OpeningRejection.MissingMaterial }
                ? (byte)0x16 : QuestClearCouponPayloadCodec.SilentFailure;
            await RefuseAsync(connection, message, branch == Branch.Coupon, ct, error).ConfigureAwait(false);
            if (branch is Branch.Fatigue or Branch.DimensionEntry && actionFailure is OpeningRejectedException)
                await SendItemUsageAsync(context, session, ct).ConfigureAwait(false);
            return false;
        }
        if (action.StoryBook is { } opening)
        {
            storyBooks.Arm(session, opening);
            await outbox.RegisterCmdAsync(connection,
                new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }, ct)
                .ConfigureAwait(false);
            return true;
        }
        if (action.Beanstalk is { } feedResult)
        {
            if (!sessions.IsInWorld(session)) return false;
            var reply = new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action };
            await outbox.RegisterBatchAsync(command.Dispatch.Connection,
                BeanstalkFeedProjection.Messages(reply, message.SourceSlot, feedResult, clock.GetUtcNow()), ct).ConfigureAwait(false);
            logger.LogInformation("Beanstalk feed committed from inventory character={Character} slot={Slot} stage={Stage}",
                session.CharacterId, message.SourceSlot, feedResult.Stage);
            return true;
        }
        var receipt = action.Inventory ?? throw new InvalidOperationException("Stackable action returned no inventory receipt.");
        if (action.GuessNumber is { } digitUse)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: [new GuessNumberStateMessage(digitUse.State), GuessNumberNotice.OpenedDigit(digitUse.Digit)]), ct).ConfigureAwait(false);
        }
        else if (action.BingoBox is { } bingoBox)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: BingoNativeFrames.Opened(bingoBox)), ct).ConfigureAwait(false);
            logger.LogInformation("Bingo cube opened character={CharacterId} slot={Slot} item={ItemId} drawn={Drawn}",
                session.CharacterId, message.SourceSlot, sourceItemId, bingoBox.Drawn);
        }
        else if (action.BalloonBox is { } boxResult)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: [new LuckyBalloon.LuckyBalloonBoardMessage(boxResult.State)]), ct).ConfigureAwait(false);
        }
        else if (branch == Branch.LostLand)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: action.Movement is { } movement ? [DungeonRoomTransitionProjection.StartMap(movement)] : []), ct).ConfigureAwait(false);
            logger.LogInformation("LostLand consumable accepted character={CharacterId} slot={Slot} action={Action}",
                session.CharacterId, message.SourceSlot, message.Action);
        }
        else if (branch is Branch.Entry or Branch.DimensionEntry or Branch.EpicRoad)
        {
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }]), ct).ConfigureAwait(false);
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new UsageQuotaViewChanged(session.CharacterId, branch == Branch.DimensionEntry
                    ? UsageQuotaFamily.DimensionDungeon : branch == Branch.EpicRoad
                        ? UsageQuotaFamily.EpicRoad : UsageQuotaFamily.HerasDungeon), ct).ConfigureAwait(false);
            if (branch == Branch.DimensionEntry)
                await SendItemUsageAsync(context, session, ct).ConfigureAwait(false);
        }
        else if (branch == Branch.Fatigue)
        {
            var balance = await fatigue.BalanceOfAsync(session.CharacterId, ct).ConfigureAwait(false);
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters([session.CharacterId]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: [new FatigueNotification(balance)]), ct).ConfigureAwait(false);
            await SendItemUsageAsync(context, session, ct).ConfigureAwait(false);
            logger.LogInformation("Fatigue potion used character={CharacterId} slot={Slot} remaining={Remaining}", session.CharacterId, message.SourceSlot, balance.Remaining);
        }
        else if (branch is Branch.LuckyStar or Branch.AuraSkinSlot or Branch.GuildDungeonExtension or Branch.Beanstalk
            or Branch.MaterialCompound or Branch.GrowthWeaponDuration or Branch.Snorkeling)
        {
            var following = branch == Branch.AuraSkinSlot
                ? await ProjectAuraSkinSlotAsync(session, receipt.PreparedAt, ct).ConfigureAwait(false)
                : [];
            if (branch == Branch.Snorkeling)
            {
                var snapshot = await units.ReadOnlyAsync(context, new("ReadSnorkeling", [selected.Recipient]), async token =>
                    new SnorkelingSnapshot(await snorkeling.ReadAsync(session.AccountId, receipt.PreparedAt, token).ConfigureAwait(false)), ct)
                    .ConfigureAwait(false);
                if (snapshot.State is { } state) following = [new SnorkelingStateMessage(state)];
            }
            await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new OpeningCompleted(receipt, [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                    FollowingMessages: following), ct).ConfigureAwait(false);
        }
        else await ProjectCouponAsync(session, message, action.Coupon!, ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<IReadOnlyList<IServerNetworkMessage>> ProjectAuraSkinSlotAsync(
        SelectedSessionIdentity session, DateTimeOffset at, CancellationToken ct)
    {
        try
        {
            var current = await currentViews.TryLoadAsync(session, ct).ConfigureAwait(false);
            return current is null ? [] : [ExtendedUserStateMessage.FromCurrent(current, at)];
        }
        catch (Exception failure) when (CanRefuse(failure))
        {
            logger.LogError(failure, "Aura skin slot committed but the USERINFO projection failed character={CharacterId}", session.CharacterId);
            return [];
        }
    }

    private async ValueTask SendItemUsageAsync(CommandExecutionContext context, SelectedSessionIdentity session, CancellationToken ct)
    {
        var snapshot = await units.ReadOnlyAsync(context, new("ItemUsageSnapshot", [], Footprint: CommandFootprintMode.None),
            token => ItemUsageSnapshotReader.ReadAsync(usage, sessions, clock, session, token), ct).ConfigureAwait(false);
        if (!snapshot.IsCurrent || !sessions.IsInWorld(session)) return;
        var messages = ItemUsageCountMessage.FullSnapshot(snapshot.Items).Cast<IGameNotiMessage>()
            .Concat(ItemUsageCooldownProjection.Snapshot(snapshot.Items, snapshot.At)).ToArray();
        foreach (var message in messages)
        {
            if (!sessions.IsInWorld(session)) return;
            await outbox.RegisterSessionNotiAsync(session, message, ct).ConfigureAwait(false);
        }
    }
    private async ValueTask ProjectCouponAsync(SelectedSessionIdentity session, QuestClearCouponRequest message, QuestClearCouponResult result, CancellationToken ct)
    {
        logger.LogInformation("Quest clear coupon used character={CharacterId} sourceSlot={Slot} completedCount={Count}",
            session.CharacterId, message.SourceSlot, result.CompletedQuestIds.Count);
        logger.LogDebug("Quest clear coupon completed quests character={CharacterId} questIds={QuestIds}",
            session.CharacterId, string.Join(',', result.CompletedQuestIds));

        // The absolute inventory corrects any local decrement made by the ACK. The
        // projection follows the ACK; the two quest-log projections do not depend on offers.
        var following = new List<IServerNetworkMessage>();
        try
        {
            var log = questLogs.LogOf(session.AccountId, session.CharacterId);
            var cleared = await log.ClearedAsync(ct).ConfigureAwait(false);
            var carried = await log.CarriedAsync(ct).ConfigureAwait(false);
            if (mirror is not null) carried = (await mirror.MergeAsync(session.CharacterId, new(carried), ct).ConfigureAwait(false)).Quests;
            following.AddRange(QuestClearCouponProjection.FromLog(cleared, carried));
        }
        catch (Exception failure) when ((failure is not OperationCanceledException) && !Dfo.Server.Abstractions.Transactions.TransactionOutcomeUncertainException.Contains(failure))
        {
            logger.LogError(failure, "Quest clear coupon committed but quest log refresh failed character={CharacterId}",
                session.CharacterId);
        }
        try
        {
            var current = await currentViews.TryLoadAsync(session, ct).ConfigureAwait(false);
            if (current is not null && result.PermanentAttributesChanged)
                following.Add(ExtendedUserStateMessage.FromCurrent(current, result.Inventory.PreparedAt));
            var progression = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (current is not null && progression is not null)
            {
                current = await offers.RefreshAsync(current, session.AccountId, session.CharacterId,
                    progression.Level, ct).ConfigureAwait(false);
                following.Add(new AvailableQuestListMessage(progression.Level, current.World.Content.AvailableQuests));
            }
            else logger.LogWarning("Quest clear coupon committed but offer projection unavailable character={CharacterId}",
                session.CharacterId);
        }
        catch (Exception failure) when ((failure is not OperationCanceledException) && !Dfo.Server.Abstractions.Transactions.TransactionOutcomeUncertainException.Contains(failure))
        {
            logger.LogError(failure, "Quest clear coupon committed but offer refresh failed character={CharacterId}",
                session.CharacterId);
        }
        await projections.ProjectAsync(new NotificationAudience.TheseCharacters([session.CharacterId]),
            new OpeningCompleted(result.Inventory,
                [new QuestClearCouponResponse(true, message.SourceSlot, message.Container) { Action = message.Action }],
                FollowingMessages: following), ct).ConfigureAwait(false);
    }

    private ValueTask RefuseAsync(NetworkConnectionId connection, QuestClearCouponRequest request, bool sanitize, CancellationToken ct,
        byte error = QuestClearCouponPayloadCodec.SilentFailure) =>
        outbox.RegisterCmdAsync(connection, new QuestClearCouponResponse(false,
            sanitize && request.SourceSlot < 0 ? (short)0 : request.SourceSlot, sanitize && request.Container != 0 ? (byte)0 : request.Container)
        { Action = request.Action, ErrorCode = error }, ct);
    private static bool CanRefuse(Exception failure) => failure is not OperationCanceledException && !TransactionOutcomeUncertainException.Contains(failure);
    private enum Branch { Entry, Fatigue, Coupon, LostLand, LuckyStar, AuraSkinSlot, ListedTicket, GuildDungeonExtension, DimensionEntry, StoryBook, Beanstalk, MaterialCompound, LuckyBalloonBox, GrowthWeaponDuration, Snorkeling, GuessNumberDigit, BingoBox, EpicRoad }
    private sealed record ActionOutcome(OpeningInventoryReceipt? Inventory, QuestClearCouponResult? Coupon, Exception? Failure,
        DungeonRoomVisit? Movement = null, StoryBookOpening? StoryBook = null, BeanstalkFeedResult? Beanstalk = null,
        LuckyBalloonBoxOpened? BalloonBox = null, GuessNumberDigitUse? GuessNumber = null, BingoNativeResult? BingoBox = null);
}
