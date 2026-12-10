using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Protocol.Game.DeleteItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.GroundPickup;
using Dfo.Server.Protocol.Game.IllusionTowerContinue;
using Dfo.Server.Protocol.Game.IllusionTowerInfo;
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
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.GuildVolunteers;
using Dfo.Server.Protocol.Game.IllusionTowerStage;
using Dfo.Server.Protocol.Game.BossTowerMap;
using Dfo.Server.Protocol.Game.IllusionTowerMap;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.SeaChase;
using Microsoft.Extensions.Logging;
namespace Dfo.Server.Protocol.Game;
internal sealed partial class GameMapLoadingCommandHandler :
    ICommandHandler<GameFinishLoadingCommand, bool>, ICommandHandler<GameMoveMapCommand, bool>,
    ICommandHandler<GameIllusionTowerStageCommand, bool>, ICommandHandler<GameSeaChaseResultCommand, bool>
{
    private readonly ISelectedSessionDomainService sessions;
    private readonly ICommandProjections projections;
    private readonly ILogger logger;
    private readonly IBossTowerDomainService bossTowers;
    private readonly IIllusionTowerDomainService illusionTowers;
    private readonly ITowerRunKind bossKind;
    private readonly ITowerRunKind illusionKind;
    private readonly IDungeonParticipationDomainService participation;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandWorkUnits workUnits;
    private readonly IOnlineUserQueryDomainService onlineUsers;
    private readonly IPartyService parties;

    private readonly IDungeonRunEntryDomainService runs;
    private readonly IDungeonVisitDomainService visits;
    private readonly DungeonRunDeliveryRegistry registry;
    private readonly ICharacterFatigueDomainService fatigue;
    private readonly IHotTimePlayerDomainService hotTime;
    private readonly IWeaknessDomainService weaknessState;
    private readonly ICommandConnectionClosures closures;
    private readonly IGameCommandOutbox mapOutbox;
    private readonly IGuardianAltarDomainService guardian;
    private readonly Dfo.Server.Abstractions.Raids.IAntonRaidDomainService antonRaid;
    private readonly IGuildVolunteerDomainService volunteers;
    private readonly TimeProvider clock;
    public GameMapLoadingCommandHandler(ISelectedSessionDomainService sessions, IDungeonRunEntryDomainService runs,
        IDungeonVisitDomainService visits, DungeonRunDeliveryRegistry registry, IPartyService parties,
        ICharacterFatigueDomainService fatigue, IWeaknessDomainService weaknessState,
        IBossTowerDomainService bossTowers, IIllusionTowerDomainService illusionTowers,
        IDungeonParticipationDomainService participation, ICommandProjections projections, IGameCommandOutbox outbox, ICommandWorkUnits units,
        ICommandConnectionClosures closures, IOnlineUserQueryDomainService onlineUsers,
        ILogger<GameMapLoadingCommandHandler> logger, IGuardianAltarDomainService guardian,
        Dfo.Server.Abstractions.Raids.IAntonRaidDomainService antonRaid,
        IGuildVolunteerDomainService volunteers, TimeProvider clock, IHotTimePlayerDomainService hotTime)

    {
        this.sessions = sessions; this.projections = projections; this.logger = logger; this.bossTowers = bossTowers; this.illusionTowers = illusionTowers; bossKind = new BossTowerRunKind(bossTowers); illusionKind = new IllusionTowerRunKind(illusionTowers); this.participation = participation; this.outbox = outbox; this.workUnits = units; this.onlineUsers = onlineUsers; this.parties = parties;
        this.runs = runs; this.visits = visits; this.registry = registry;
        this.fatigue = fatigue; this.weaknessState = weaknessState; this.closures = closures; this.mapOutbox = outbox;
        this.guardian = guardian;
        this.antonRaid = antonRaid;
        this.volunteers = volunteers;
        this.clock = clock;
        this.hotTime = hotTime;
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameFinishLoadingCommand command, CancellationToken token)
    {
        var id = command.Dispatch.Connection.ConnectionId;
        if (GameRequestFreshness.IsStale(command.Input.Metadata)) return true;
        // No session, town and ordinary runs all fall to the ordinary flow, which also answers town loads.
        var session = sessions.FindByConnection(id);
        switch (session is null ? null : DungeonLocator.Locate(session, participation, bossTowers, illusionTowers))
        {
            case DungeonPlace.InBossTower boss:
                await CompleteBossLoadingAsync(execution, boss, token).ConfigureAwait(false);
                return true;
            case DungeonPlace.InIllusionTower illusion:
                await CompleteIllusionLoadingAsync(execution, illusion, token).ConfigureAwait(false);
                return true;
        }
        var completed = await CompleteOrdinaryLoadingAsync(id, token).ConfigureAwait(false);
        var selected = sessions.FindByConnection(id);
        if (completed && selected is not null
            && runs.Find(selected.CharacterId) is { Layout.Mode.Kind: DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase, Layout.IsPractice: false, RoomVersion: 0 })
            await GuildVolunteerDelivery.SendAsync(volunteers, workUnits, outbox, execution, selected, clock.GetUtcNow(),
                includeRoster: false, token).ConfigureAwait(false);
        if (completed && selected is not null
            && runs.Find(selected.CharacterId) is { Layout.Mode: DungeonRunMode.AntonRaid, RoomVersion: 0 } raidRun)
        {
            await workUnits.WriteAsync(execution, new("anton-raid.ready", [CaptureParticipant(selected)]),
                async (_, ct) =>
                {
                    await antonRaid.RegisterReadyAsync(selected, raidRun, ct).ConfigureAwait(false);
                    return true;
                }, token).ConfigureAwait(false);
        }
        if (completed && selected is not null && runs.Find(selected.CharacterId) is { Layout.Mode: DungeonRunMode.Guardian } activity)
        {
            var result = await workUnits.WriteAsync(execution, new("guardian-altar.ready", [CaptureParticipant(selected)]),
                async (_, ct) => new GuardianAltar.GuardianAltarMutation(Action: await guardian.ReadyAsync(selected, activity.RunId, ct).ConfigureAwait(false)), token).ConfigureAwait(false);
            if (result.Action is { } ready)
                logger.LogInformation("Guardian altar ready run={RunId} map={MapId} difficulty={Difficulty} round={Round} basis={Basis} generation={Generation} firstSpawnMs={FirstSpawn} nextActor={NextActor} initialActors={Actors}",
                    activity.RunId, ready.State.Admission.Map.MapId, ready.State.Admission.Difficulty,
                    ready.State.Admission.Stage.Survival ? ready.State.Admission.SurvivalRound : 1, ready.State.Admission.BasisLevel,
                    ready.State.Generation, ready.State.PlannedSpawns.IsEmpty ? -1 : ready.State.PlannedSpawns[0].OffsetMilliseconds,
                    ready.State.NextActorSequence, string.Join(";", activity.CurrentCellState.Actors.Select(actor =>
                        $"{actor.Sequence}:{actor.Actor.Code}:{actor.Actor.Level}:{actor.Actor.ActorType}")));
        }
        if (!completed)
            logger.LogWarning("Finish loading {ConnectionId}: stale or missing selected-session generation", id);
        else
            logger.LogInformation("Finish loading {ConnectionId}: releasing the current map ({First},{Second})",
                id, command.Input.First, command.Input.Second);
        return completed;
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameMoveMapCommand command, CancellationToken token)
    {
        var context = command.Dispatch; var message = command.Input;
        if (GameRequestFreshness.IsStale(message.Metadata))
        {
            logger.LogWarning("Move-map ignored connection={ConnectionId} sequence={Sequence} ordinal={Ordinal} target=({X},{Y}) reason=StaleSequence",
                context.Connection.ConnectionId, message.Metadata.Sequence, message.Metadata.InboundOrdinal, message.NextX, message.NextY);
            return true;
        }
        if (logger.IsEnabled(LogLevel.Debug))
            logger.LogDebug("Move map received connection={ConnectionId} sequence={Sequence} ordinal={Ordinal} target=({X},{Y}) path=({PathX},{PathY})",
                context.Connection.ConnectionId, message.Metadata.Sequence, message.Metadata.InboundOrdinal,
                message.NextX, message.NextY, message.PathPositionX, message.PathPositionY);
        var session = sessions.FindByConnection(context.Connection.ConnectionId);
        if (session is null)
        {
            logger.LogDebug(
                "Move map {ConnectionId}: no published session, ignoring ({X},{Y})",
                context.Connection.ConnectionId, message.NextX, message.NextY);
            return true;
        }
        switch (DungeonLocator.Locate(session, participation, bossTowers, illusionTowers))
        {
            case DungeonPlace.InBossTower boss:
                await AdvanceBossAsync(execution, context.Connection.ConnectionId, boss, message.Metadata, message.NextX, message.NextY, token).ConfigureAwait(false);
                logger.LogDebug("Move map routed connection={ConnectionId} sequence={Sequence} route=BossTower", context.Connection.ConnectionId, message.Metadata.Sequence);
                return true;
            case DungeonPlace.InIllusionTower illusion:
                await AdvanceIllusionAsync(execution, illusion, token).ConfigureAwait(false);
                logger.LogDebug("Move map routed connection={ConnectionId} sequence={Sequence} route=IllusionTower", context.Connection.ConnectionId, message.Metadata.Sequence);
                return true;
            default:
                await MoveOrdinaryAsync(execution, context, message, session, token).ConfigureAwait(false);
                return true;
        }
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameIllusionTowerStageCommand command, CancellationToken token)
    {
        // Mode 2 reports clear before dialogue; actor deaths own clear, MOVE_MAP alone advances.
        if (command.Input.Mode == 1)
            _ = await StartIllusionAsync(execution, command.Dispatch.Connection.ConnectionId, command.Input.Metadata, token).ConfigureAwait(false);
        return true;
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSeaChaseResultCommand command,
        CancellationToken token)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)) return false;
        var connection = command.Dispatch.Connection.ConnectionId;
        logger.LogDebug("Sea chase result connection={ConnectionId} sequence={Sequence} ordinal={Ordinal} participants={ParticipantCount}",
            connection, input.Metadata.Sequence, input.Metadata.InboundOrdinal, input.ParticipantCount);
        var session = sessions.FindByConnection(connection);
        if (session is null || !sessions.IsInWorld(session)
            || runs.Find(session.CharacterId) is not { Layout.Mode: DungeonRunMode.SeaChase } current
            || !FindMoveRecipients(session, current.RunId).Contains(session)) return false;

        var attempt = await workUnits.WriteAsync(execution, new("finish-sea-chase", []),
            (_, ct) => visits.FinishSeaChaseAsync(session.CharacterId, current, input.ParticipantCount, ct), token)
            .ConfigureAwait(false);
        if (attempt.Failure is { } reason)
        {
            logger.LogDebug("Sea chase result refused run={RunId} room={RoomId} reason={Reason}",
                current.RunId, current.CurrentRoomMapId, reason);
            return false;
        }
        if (attempt.Visit is { } visit)
            await PublishRoomMoveAsync(session, current, visit, input.Metadata.Sequence, token).ConfigureAwait(false);
        if (sessions.IsInWorld(session))
            await outbox.RegisterCmdAsync(connection, new SeaChaseResultAccepted(), token).ConfigureAwait(false);
        return true;
    }

    private ValueTask LoadingReadyAsync(SelectedSessionIdentity session, DungeonRunState expected, CancellationToken token)
    { _ = runs.TryMarkParticipantReady(session.CharacterId, expected.RunId, expected.RoomVersion); return ValueTask.CompletedTask; }
    private bool IsCurrentSession(SelectedSessionIdentity session, NetworkConnectionId id) => session.ConnectionId == id && sessions.IsInWorld(session);
    private IReadOnlyList<SelectedSessionIdentity> FindMoveRecipients(SelectedSessionIdentity actor, DungeonRunId id) =>
        DungeonPartyRecipients.FindCurrent(parties, sessions, runs, registry, actor, id);
    private ValueTask<DungeonMoveAttempt> MoveRoomAsync(CommandExecutionContext execution,
        SelectedSessionIdentity session, DungeonRunState current, MazeCell target, CancellationToken token) =>
        workUnits.WriteAsync(execution, new("move-dungeon-room", []),
            (_, ct) => visits.TryMoveAsync(session.CharacterId, current, target, ct), token);
    private async ValueTask MoveFatigueAsync(SelectedSessionIdentity session, CancellationToken token)
    {
        var at = clock.GetUtcNow();
        var balance = await fatigue.BalanceOfAsync(session.CharacterId, token).ConfigureAwait(false);
        var buffs = HotTime.HotTimeClientProjection.Frames(await hotTime.ReadBuffAsync(session, at, token).ConfigureAwait(false));
        if (sessions.IsInWorld(session))
        {
            await RegisterNotiAsync(session.ConnectionId, new Fatigue.FatigueNotification(balance), token).ConfigureAwait(false);
            foreach (var buff in buffs)
                await RegisterNotiAsync(session.ConnectionId, buff, token).ConfigureAwait(false);
        }
    }
    private ValueTask RegisterNotiAsync(NetworkConnectionId id, IGameNotiMessage message, CancellationToken token) => mapOutbox.RegisterNotiAsync(id, message, token);
    private ValueTask LoadingWeaknessAsync(SelectedSessionIdentity session, CancellationToken token) => sessions.IsInWorld(session)
        ? RegisterNotiAsync(session.ConnectionId, new WeaknessProjectionNotification(weaknessState.For(session.CharacterId).Value), token)
        : ValueTask.CompletedTask;
    private ValueTask<NotificationDelivery> LoadingQuotaAsync(SelectedSessionIdentity session, UsageQuotaFamily family, CancellationToken token) =>
        projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), new UsageQuotaViewChanged(session.CharacterId, family), token);
    private async ValueTask LoadingMechanismsAsync(SelectedSessionIdentity session, DungeonRunState current, CancellationToken token)
    {
        var states = current.CurrentCellState.Mechanisms;
        if (states.Count == 0 || states.Any(state => state.StartedAt is null)) return;
        var audience = sessions.FindByCharacter(session.CharacterId) is { } recipient ? new[] { recipient } : [];
        var result = await projections.ProjectAsync(new NotificationAudience.TheseSessions(audience),
            new DungeonRoomMechanismsNotification(new(current.RunId, current.CurrentCell, current.RoomVersion, states, [session.CharacterId])), token).ConfigureAwait(false);
        if (result.Attempts.Any(attempt => attempt.Outcome == NotificationOutcome.Failed))
            throw new IOException("Room mechanism projection failed; the current snapshot will be retried.");
    }
}
