using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Protocol.Game.DeleteItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.GroundPickup;
using Dfo.Server.Protocol.Game.IllusionTowerContinue;
using Dfo.Server.Protocol.Game.IllusionTowerInfo;
using Dfo.Server.Protocol.Game.IllusionTowerMap;
using Dfo.Server.Protocol.Game.IllusionTowerRanking;
using Dfo.Server.Protocol.Game.IllusionTowerReward;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game.Weakness;
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Party;
using Microsoft.Extensions.Logging;
namespace Dfo.Server.Protocol.Game.GroundPickup;

internal sealed partial class GameGetItemCommandHandler : ICommandHandler<GameGetItemCommand,bool>,
    ICommandHandler<EpicLootChoiceCommand, bool>, ICommandHandler<EpicLootTick, bool>
{
    private readonly ISelectedSessionDomainService sessions;
    private readonly ILogger logger;
    private readonly IBossTowerDomainService bossTowers;
    private readonly IIllusionTowerDomainService illusionTowers;
    private readonly ITowerRunKind bossKind;
    private readonly ITowerRunKind illusionKind;
    private readonly IDungeonParticipationDomainService participation;
    private readonly TimeProvider clock;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandWorkUnits workUnits;
    private readonly IOnlineUserQueryDomainService onlineUsers;
    private readonly IPartyService parties;

    private readonly IDungeonRunQueryDomainService runs;
    private readonly IDungeonRunProjectionDomainService registry;
    private readonly IDungeonClearDomainService clearEvaluator;
    private readonly IQuestQueryDomainService quests;
    private readonly IGroundPickupDomainService floor;
    private readonly ICommandConnectionClosures closures;
    private readonly Dfo.Server.Abstractions.Raids.IAntonRaidDomainService raids;
    private readonly IEpicLootDomainService epicLoot;
    private readonly ICharacterIdentityQueryDomainService identities;
    private readonly IItemCatalogDomainService items;

    public GameGetItemCommandHandler(ISelectedSessionDomainService sessions, IDungeonRunQueryDomainService runs,
        IDungeonRunProjectionDomainService registry, IPartyService parties, IDungeonClearDomainService clearEvaluator,
        IGroundPickupDomainService floor, IQuestQueryDomainService quests, IBossTowerDomainService bossTowers, IIllusionTowerDomainService illusionTowers,
        IDungeonParticipationDomainService participation, IOnlineUserQueryDomainService onlineUsers, ICommandWorkUnits units, IGameCommandOutbox outbox,
        ICommandConnectionClosures closures, TimeProvider clock, ILogger<GameGetItemCommandHandler> logger,
        Dfo.Server.Abstractions.Raids.IAntonRaidDomainService raids, IEpicLootDomainService epicLoot,
        ICharacterIdentityQueryDomainService identities, IItemCatalogDomainService items)

    {
        this.sessions = sessions; this.logger = logger; this.bossTowers = bossTowers; this.illusionTowers = illusionTowers; bossKind = new BossTowerRunKind(bossTowers); illusionKind = new IllusionTowerRunKind(illusionTowers); this.participation = participation; this.clock = clock; this.outbox = outbox; this.workUnits = units; this.onlineUsers = onlineUsers; this.parties = parties;
        this.runs=runs;this.registry=registry;this.clearEvaluator=clearEvaluator;this.quests=quests;
        this.floor=floor;this.closures=closures;
        this.raids = raids;
        this.epicLoot = epicLoot;
        this.identities = identities;
        this.items = items;
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution,GameGetItemCommand command,CancellationToken token)
    {
        var connectionId=command.Dispatch.Connection.ConnectionId;var message=command.Input;
        if(GameRequestFreshness.IsStale(message.Metadata))return true;
        var session=sessions.FindByConnection(connectionId);
        if(session is null)
        {
            logger.LogWarning("Get item {ConnectionId}: no published session, ignoring drop {Number}",connectionId,message.GroundDropNumber);
            return true;
        }
        switch(DungeonLocator.Locate(session,participation,bossTowers,illusionTowers))
        {
            case DungeonPlace.InBossTower boss:
                await PickupBossAsync(execution,connectionId,boss,message.Metadata,message.GroundDropNumber,token).ConfigureAwait(false);return true;
            case DungeonPlace.InIllusionTower illusion:
                await PickupIllusionAsync(execution,connectionId,illusion,message.GroundDropNumber,token).ConfigureAwait(false);return true;
            default:
                await PickupOrdinaryAsync(execution,command.Dispatch.Connection,session,message,token).ConfigureAwait(false);return true;
        }
    }
    private async ValueTask PickupOrdinaryAsync(CommandExecutionContext execution, NetworkConnectionContext connection,
        SelectedSessionIdentity session, GetItemRequest request, CancellationToken token)
    {
        var run = runs.Find(session.CharacterId);
        if (!sessions.IsInWorld(session)) return;
        var groundDropNumber = request.GroundDropNumber;
        var awardee = session;
        string? rollText = null;
        IReadOnlyList<SelectedSessionRecipient> writeParticipants = [];
        if (run is not null)
        {
            var recipients = FindRecipients(session, run.RunId);
            if (!recipients.Contains(session)
                || await TryOpenEpicLootAsync(run, session, groundDropNumber, recipients, token).ConfigureAwait(false))
                return;

            if (request.RollRequested && floor.DrawSharedEquipment(run, groundDropNumber, session.CharacterId,
                    recipients.Select(member => member.CharacterId).ToHashSet()) is { } dice)
            {
                if (dice.Winner is not { } winner)
                {
                    await outbox.RegisterCmdAsync(session.ConnectionId, new GetItemResponse(false, 0x01), token)
                        .ConfigureAwait(false);
                    return;
                }

                awardee = recipients.Single(member => member.CharacterId == winner);
                var requester = new SelectedSessionRecipient(session, connection, request.Metadata);
                writeParticipants = awardee == session ? [requester] : [requester, CaptureParticipant(awardee)];
                rollText = await PreparePickupRollAsync(dice, winner, token).ConfigureAwait(false);
            }
        }
        var input = new GroundPickupInput(awardee.AccountId, awardee.CharacterId, groundDropNumber,
            run?.RunId ?? default, run?.RoomVersion);
        var result = await workUnits.WriteAsync(execution, new("pick-up-ground-drop", writeParticipants),
            (_, ct) => PickUpAsync(input, ct), token).ConfigureAwait(false);
        // The committed quest pickup changes authoritative clear state before any currentness-dependent projection.
        var clear = await EvaluateClearAsync(clearEvaluator, awardee, result).ConfigureAwait(false);
        if (result.Status is GroundPickupStatus.Banked or GroundPickupStatus.PickedUp or GroundPickupStatus.EpicPieceCollected)
        {
            logger.LogInformation("Get item {ConnectionId} user={WireUserId}: drop {Number} status={Status} item={ItemId} recipient={Recipient} slot={Slot} amount={Amount} total={Total}",
                connection.ConnectionId, session.WireUserId, groundDropNumber, result.Status, result.ItemId,
                awardee.WireUserId, result.SlotIndex, result.Amount, result.Total);
            _ = await DeliverPickupAsync(session, result, token, awardee,
                rollText is null ? null : DiceNotice(rollText, "获得装备")).ConfigureAwait(false);
            if(clear is not null)
                _ = await DungeonClearCommandProjection.DeliverAsync(sessions, runs, FindRecipients(awardee, clear.RunId),
                    quests, outbox, awardee, clear, token, raidSettling: raids.SettlementOf(awardee) is not null).ConfigureAwait(false);
            return;
        }
        logger.LogInformation("Get item {ConnectionId} user={WireUserId}: drop {Number} refused as {Status}",
            connection.ConnectionId, session.WireUserId, groundDropNumber, result.Status);
        if (rollText is not null)
            await RefuseDicePickupAsync(session, run!.RunId, rollText, result.Status, token).ConfigureAwait(false);
        else if (result.Status is GroundPickupStatus.InventoryFull)
            await RefuseInventoryFullAsync(session, token).ConfigureAwait(false);
    }
    private IReadOnlyList<SelectedSessionIdentity> FindRecipients(SelectedSessionIdentity requester,DungeonRunId runId) =>
        DungeonPartyRecipients.FindCurrent(parties,sessions,runs,registry,requester,runId);
}
