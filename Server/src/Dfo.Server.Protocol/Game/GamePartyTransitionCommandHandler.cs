using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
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
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Altar;
using Dfo.Server.Protocol.Game.AntonRaid;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game.Weakness;
using Microsoft.Extensions.Logging;
namespace Dfo.Server.Protocol.Game;
internal sealed partial class GamePartyTransitionCommandHandler :
    ICommandHandler<GameEplpCommand, bool>, ICommandHandler<GameGiveUpGameCommand, bool>,
    ICommandHandler<GameLeavePartyCommand, bool>, ICommandHandler<GameRemovePartyMemberCommand, bool>,
    ICommandHandler<GameChangePartyLeaderCommand, bool>
{
    private readonly ISelectedSessionDomainService sessions;
    private readonly ITownAreaDomainService townAreas;
    private readonly TownReturnProjection townReturn;
    private readonly ICommandProjections projections;
    private readonly IPartyProjectionStateDomainService projectionState;
    private readonly ILogger logger;
    private readonly ISelectedCharacterCurrentViewDomainService currentViews;
    private readonly ICharacterStateProjectionDomainService currentState;
    private readonly ICharacterDomainService characters;
    private readonly IOnlineCharacterRuntimeDomainService onlineCharacters;
    private readonly ITownTransitDomainService transit;
    private readonly IBossTowerDomainService bossTowers;
    private readonly IIllusionTowerDomainService illusionTowers;
    private readonly ITowerRunKind bossKind;
    private readonly ITowerRunKind illusionKind;
    internal TowerPartyDeparture Departures { get; }
    private readonly IDungeonParticipationDomainService participation;
    private readonly TimeProvider clock;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandConnectionClosures closures;
    private readonly IWeaknessDomainService weaknessState;
    private readonly ICommandWorkUnits workUnits;
    private readonly IOnlineUserQueryDomainService onlineUsers;
    private readonly IPartyService parties;
    private const bool projectWeakness = true;

    private readonly IDungeonRunDepartureDomainService runs;
    private readonly IDungeonExitDomainService exits;
    private readonly DungeonRunDeliveryRegistry registry;
    private readonly IDungeonDepartureTrigger dungeonDepartures;
    private readonly IDungeonEntryIntentDomainService entryIntents;
    private readonly IAltarDungeonDomainService altars;
    private readonly IOutboundOrdering ordering;
    private readonly IGuardianAltarDomainService guardian;
    private readonly IAntonRaidDomainService raids;
    private readonly AntonRaidSquadProjection raidSquads;
    private readonly IPartyAdmissionDomainService admission;
    public GamePartyTransitionCommandHandler(ISelectedSessionDomainService sessions,
        ISelectedCharacterCurrentViewDomainService currentViews, IOnlineCharacterRuntimeDomainService onlineCharacters,
        IDungeonRunDepartureDomainService runs, IDungeonExitDomainService exits, DungeonRunDeliveryRegistry registry, IPartyService parties,
        ITownAreaDomainService townAreas, ICommandProjections projections, IPartyProjectionStateDomainService projectionState,
        ICharacterStateProjectionDomainService currentState, ICharacterDomainService characters,
        ITownTransitDomainService transit, IBossTowerDomainService bossTowers, IIllusionTowerDomainService illusionTowers,
        IDungeonParticipationDomainService participation,
        IOnlineUserQueryDomainService onlineUsers, ICommandWorkUnits units, IGameCommandOutbox outbox,
        ICommandConnectionClosures closures, IDungeonDepartureTrigger departures,
        IDungeonEntryIntentDomainService entryIntents, IAltarDungeonDomainService altars,
        IWeaknessDomainService weakness, TimeProvider clock,
        ILogger<GamePartyTransitionCommandHandler> logger, IOutboundOrdering ordering, IGuardianAltarDomainService guardian,
        IAntonRaidDomainService raids, AntonRaidSquadProjection raidSquads, IPartyAdmissionDomainService admission, TownReturnProjection townReturn)

    {
        this.sessions = sessions; this.townAreas = townAreas; this.projections = projections; this.projectionState = projectionState; this.logger = logger; this.currentViews = currentViews; this.currentState = currentState; this.characters = characters; this.onlineCharacters = onlineCharacters; this.transit = transit; this.bossTowers = bossTowers; this.illusionTowers = illusionTowers; bossKind = new BossTowerRunKind(bossTowers); illusionKind = new IllusionTowerRunKind(illusionTowers); this.participation = participation; this.clock = clock; this.outbox = outbox; this.closures = closures; this.weaknessState = weakness; this.workUnits = units; this.onlineUsers = onlineUsers; this.parties = parties;
        this.runs = runs; this.exits = exits; this.registry = registry; this.dungeonDepartures = departures;
        this.entryIntents = entryIntents; this.altars = altars; this.ordering = ordering;
        this.guardian = guardian;
        this.raids = raids;
        this.raidSquads = raidSquads;
        this.admission = admission;
        this.townReturn = townReturn;
        Departures = new TowerPartyDeparture(this.sessions, this.onlineUsers, this.characters, this.clock, this.outbox,
            this.currentViews, this.currentState, this.onlineCharacters, workUnits, this.closures, closeTargets, this.logger,
            ReturnTownIsolatedAsync);
    }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameEplpCommand command, CancellationToken ct)
    { await EplpAsync(execution, command.Dispatch, command.Input, ct).ConfigureAwait(false); return true; }
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGiveUpGameCommand command, CancellationToken ct)
    { await GiveUpAsync(execution, command.Dispatch, command.Input, ct).ConfigureAwait(false); return true; }
    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameLeavePartyCommand command, CancellationToken token) =>
        HandleMutationAsync(execution, command.Dispatch, command.Input.Metadata, PartyChange.Leave, null, token);
    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameRemovePartyMemberCommand command, CancellationToken token) =>
        HandleMutationAsync(execution, command.Dispatch, command.Input.Metadata, PartyChange.Remove, command.Input.TargetSlot, token);
    public ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameChangePartyLeaderCommand command, CancellationToken token) =>
        HandleMutationAsync(execution, command.Dispatch, command.Input.Metadata, PartyChange.Transfer, command.Input.TargetSlot, token);

    private async ValueTask EplpAsync(
        CommandExecutionContext execution, NetworkDispatchContext context,
        EplpCommandRequest message,
        CancellationToken cancellationToken)
    {
        if (GameRequestFreshness.IsStale(message.Metadata)) return;
        var session = sessions.FindByConnection(context.Connection.ConnectionId);
        switch (session is null ? null : DungeonLocator.Locate(session, participation, bossTowers, illusionTowers))
        {
            case DungeonPlace.InBossTower boss:
                await SelectBossReturnAsync(execution, boss, message.State, message.Option, cancellationToken).ConfigureAwait(false);
                return;
            case DungeonPlace.InIllusionTower illusion:
                await SelectIllusionReturnAsync(execution, illusion, message.State, message.Option, cancellationToken).ConfigureAwait(false);
                return;
            default:
                await EplpOrdinaryAsync(execution, context, message, session, cancellationToken).ConfigureAwait(false);
                return;
        }
    }

    private async ValueTask EplpOrdinaryAsync(
        CommandExecutionContext execution, NetworkDispatchContext context,
        EplpCommandRequest message, SelectedSessionIdentity? session,
        CancellationToken cancellationToken)
    {
        // Capture the source before loading any asynchronous character view.
        var currentRun = session is null ? null : runs.Find(session.CharacterId);
        // Where they are standing is asked of the service that owns it. It is recorded and dropped
        // with the published session, so this conjunct admits exactly the connections the two
        // before it do.
        var result = session is null ? null
            : await currentViews.TryLoadAsync(session, cancellationToken).ConfigureAwait(false);
        if (session is null || result is null
            || onlineCharacters.PositionOf(session) is not { } position)
        {
            logger.LogWarning(
                "Eplp command {ConnectionId}: no published session, ignoring",
                context.Connection.ConnectionId);
            return;
        }

        var isAltar = currentRun?.Layout.Mode is DungeonRunMode.Altar;
        var isGuardian = currentRun?.Layout.Mode is DungeonRunMode.Guardian;
        var leaving = message.State == EplpCommandHandler.LeaveState && exits.LeavesRun(currentRun, message.Option <= 2);
        if (message.State == EplpCommandHandler.LeaveState && currentRun is null && message.Option != 2)
        {
            logger.LogDebug("Eplp ignored after exit {ConnectionId}: state={State} option={Option} sequence={Sequence} ordinal={Ordinal}",
                context.Connection.ConnectionId, message.State, message.Option, message.Metadata.Sequence, message.Metadata.InboundOrdinal);
            return;
        }
        var roster = currentRun is not null
            ? parties.FindParty(new PartyCharacterSnapshot(
                session.AccountId, session.CharacterId, session.WireUserId, null))
            : null;
        var leaderWireUserId = roster?.LeaderWireUserId ?? session.WireUserId;
        var currentRunId = currentRun?.RunId;
        var participants = roster is not null
            ? roster.Members.OrderBy(value => value.Slot)
                .Select(value => new DungeonRunParticipant(
                    value.Character.AccountId, value.CharacterId, value.Slot,
                    value.WireUserId == leaderWireUserId))
                .Where(value => runs.Find(value.CharacterId)?.RunId == currentRunId)
                .ToArray()
            : currentRun is { Participants.Count: > 0 }
                ? currentRun.Participants.OrderBy(value => value.Slot).ToArray()
                : [new DungeonRunParticipant(session.AccountId, session.CharacterId, 0, true)];
        var leader = participants.SingleOrDefault(value => value.IsLeader);
        if (leader is null || leader.CharacterId != session.CharacterId)
        {
            logger.LogWarning(
                "Eplp command {ConnectionId}: non-leader character={CharacterId} ignored",
                context.Connection.ConnectionId, session.CharacterId.Value);
            return;
        }

        var returning = new List<ReturnMember>();
        foreach (var participant in participants)
        {
            var memberSession = sessions.TryGetInWorld(participant.CharacterId, out var inWorld) ? inWorld : null;
            var memberRuntime = memberSession is null ? null
                : await currentViews.TryLoadAsync(memberSession, cancellationToken).ConfigureAwait(false);
            if (memberSession is null
                || memberSession.AccountId != participant.AccountId
                || memberRuntime is null
                || onlineCharacters.PositionOf(memberSession) is not { } memberPosition
                || (currentRun is not null
                    && runs.Find(participant.CharacterId)?.RunId != currentRun.RunId))
            {
                continue;
            }
            returning.Add(new ReturnMember(memberSession, memberRuntime, memberPosition));
        }
        if (!returning.Any(value => value.Session == session))
            return;

        if (message.State == EplpCommandHandler.LeaveState)
        {
            if (!sessions.IsInWorld(session)
                || returning.Any(x => !sessions.IsInWorld(x.Session))
                || (!(isAltar || isGuardian) && returning.Any(x => entryIntents.Find(x.Session) is not null)))
                return;
            if (roster is not null && returning.Count != roster.Members.Length)
                return;
            if (currentRun is null
                && (onlineCharacters.StandingOf(session) is not { } member))
                return;
        }

        var runEnded = false;
        HashSet<CharacterId> endedCharacters = [];
        if (leaving)
        {
            if (isGuardian)
                _ = await workUnits.WriteAsync(execution, new("guardian-altar.exit", [CaptureParticipant(session)]),
                    async (_, token) => new GuardianAltar.GuardianAltarMutation(Action: await guardian.AbandonAsync(session, token).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false);
            if (isAltar)
                await SettleAltarExitAsync(execution, session, currentRun!.RunId, false, cancellationToken).ConfigureAwait(false);

            if (currentRun is not null)
            {
                dungeonDepartures.BeforeWrite(new(currentRun.RunId, DungeonDepartureReason.PartyReturn, currentRun,
                    [.. returning.Select(member => new DungeonDepartingMember(member.Session.CharacterId, member.Session, false))]));
                var ended = await workUnits.WriteAsync(execution, new("end-dungeon-run",
                    ProtectedParticipants(returning.Select(member => member.Session).ToArray(), session)),
                    (_, token) => exits.EndWholeRunAsync(currentRun.RunId, token), cancellationToken).ConfigureAwait(false);
                foreach (var character in ended)
                    endedCharacters.Add(character);
                runEnded = endedCharacters.Count > 0;
                await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.PartyReturn, currentRun,
                    PartyReturnMembers(currentRun.RunId, returning, endedCharacters)), cancellationToken).ConfigureAwait(false);
            }
            if (currentRun is not null && !runEnded)
                return;
            if (currentRun is not null)
            {
                returning.RemoveAll(value => !endedCharacters.Contains(value.Session.CharacterId));
                if (!returning.Any(value => value.Session == session))
                    return;
                if (exits.RechallengeIntent(currentRun, message.Option == 0) is { } rechallenge)
                    foreach (var member in returning)
                        entryIntents.RestoreIfAbsent(member.Session, rechallenge);
            }
        }

        logger.LogInformation(
            "Eplp command {ConnectionId} character={CharacterId}: state={State} option={Option}; "
                + "leaving={Leaving} runEnded={RunEnded} sourceRun={RunId} sequence={Sequence} ordinal={Ordinal}",
            context.Connection.ConnectionId,
            session.CharacterId.Value,
            message.State,
            message.Option,
            leaving,
            runEnded, currentRun?.RunId, message.Metadata.Sequence, message.Metadata.InboundOrdinal);

        // Peers must see the decision before the leader's ACK can open another selection (XO-2:
        // delivered before it, each BestEffort).
        using (ordering.Begin("XO-2 peer decisions before the leader's ACK", OutboundDelivery.BestEffort))
        {
            foreach (var member in returning.Where(value => value.Session != session))
            {
                if (!sessions.IsInWorld(member.Session))
                    continue;
                try
                {
                    await outbox.RegisterExplicitAsync(
                        member.Session.ConnectionId,
                        new GameExplicitMessageDelivery(
                            [new EplpCommandResponse(message.State, message.Option)], []),
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(error,
                        "Eplp command {ConnectionId}: peer decision delivery failed for character={CharacterId}",
                        context.Connection.ConnectionId, member.Session.CharacterId.Value);
                }
            }
            if (!sessions.IsInWorld(session))
                return;
            await outbox.RegisterExplicitAsync(
                context.Connection.ConnectionId,
                new GameExplicitMessageDelivery(
                    [new EplpCommandResponse(message.State, message.Option)], []),
                cancellationToken).ConfigureAwait(false);
        }
        if (leaving)
        {
            if (isGuardian)
                await GuardianAltar.GuardianAltarProjection.RestoreInventoryAsync(session, sessions, currentViews, currentState, outbox, cancellationToken).ConfigureAwait(false);
            await ReturnTownAsync(
                returning.Where(value => sessions.IsInWorld(value.Session))
                    .Select(value => new TownAreaEntry(
                        value.Session, value.Runtime, value.Position))
                    .ToArray(),
                cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed record ReturnMember(
        SelectedSessionIdentity Session,
        SelectCharacterResult Runtime,
        CharacterPositionState Position);

    // The returning members, plus every character the whole-run end released that did not answer the return
    // (not in the world, or its view or position could not be read): those are finished under the session the
    // run's frozen audience holds for them, if any.
    private IReadOnlyList<DungeonDepartingMember> PartyReturnMembers(
        DungeonRunId run, IReadOnlyList<ReturnMember> returning, IReadOnlySet<CharacterId> ended)
    {
        var members = returning
            .Select(member => new DungeonDepartingMember(member.Session.CharacterId, member.Session,
                ended.Contains(member.Session.CharacterId)))
            .ToList();
        var frozen = registry.Find(run);
        foreach (var character in ended)
        {
            if (returning.Any(member => member.Session.CharacterId == character))
                continue;
            members.Add(new DungeonDepartingMember(character,
                frozen.FirstOrDefault(session => session.CharacterId == character), true));
        }
        return members;
    }
    private async ValueTask GiveUpAsync(
        CommandExecutionContext execution, NetworkDispatchContext context,
        GiveUpGameRequest message,
        CancellationToken cancellationToken)
    {
        if (GameRequestFreshness.IsStale(message.Metadata))
            return;
        var session = sessions.FindByConnection(context.Connection.ConnectionId);
        if (session is null)
        {
            logger.LogWarning(
                "Give up game {ConnectionId}: no published session, ignoring",
                context.Connection.ConnectionId);
            return;
        }

        var (candidates, place) = LocatePartyOf(session, null);
        switch (place)
        {
            case DungeonPartyPlace.PartyInBossTower boss:
                _ = await CoordinateTowerPartyAsync(execution, PartyChange.Leave, session, candidates, bossKind, boss.Runs, true, new GiveUpGameResponse(), cancellationToken).ConfigureAwait(false);
                return;
            case DungeonPartyPlace.PartyInIllusionTower illusion:
                _ = await CoordinateTowerPartyAsync(execution, PartyChange.Leave, session, candidates, illusionKind, illusion.Runs, true, new GiveUpGameResponse(), cancellationToken).ConfigureAwait(false);
                return;
            default:
                await GiveUpOrdinaryAsync(execution, context, session, cancellationToken).ConfigureAwait(false);
                return;
        }
    }

    private async ValueTask GiveUpOrdinaryAsync(
        CommandExecutionContext execution, NetworkDispatchContext context,
        SelectedSessionIdentity session, CancellationToken cancellationToken)
    {
        var result = await currentViews.TryLoadAsync(session, cancellationToken)
            .ConfigureAwait(false);
        if (result is null || onlineCharacters.PositionOf(session) is not { } position)
        {
            logger.LogWarning(
                "Give up game {ConnectionId}: no published session, ignoring",
                context.Connection.ConnectionId);
            return;
        }

        var ended = false;
        PartyCommandExecution? partyExecution = null;
        if (!sessions.IsInWorld(session))
            return;
        var currentRun = runs.Find(session.CharacterId);
        if (currentRun?.Layout.Mode is DungeonRunMode.Guardian)
            _ = await workUnits.WriteAsync(execution, new("guardian-altar.give-up", [CaptureParticipant(session)]),
                async (_, token) => new GuardianAltar.GuardianAltarMutation(Action: await guardian.AbandonAsync(session, token).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false);
        if (currentRun?.Layout.Mode is DungeonRunMode.Altar)
            await SettleAltarExitAsync(execution, session, currentRun.RunId, true, cancellationToken).ConfigureAwait(false);
        if (currentRun is not null)
        {
            dungeonDepartures.BeforeWrite(new(currentRun.RunId, DungeonDepartureReason.GiveUp, currentRun,
                [new DungeonDepartingMember(session.CharacterId, session, false)]));
            var gaveUp = await workUnits.WriteAsync(execution, new("give-up-dungeon-run", [CaptureParticipant(session)]),
                (_, token) => exits.GiveUpAsync(session.CharacterId, currentRun.RunId, token), cancellationToken).ConfigureAwait(false);
            var partyResult = gaveUp.Party;
            partyExecution = new PartyCommandExecution(
                partyResult,
                PartyNotificationRecipientCapture.Capture(
                    partyResult.Notifications, sessions, townAreas));
            ended = gaveUp.Ended;
            await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.GiveUp, currentRun,
                [new DungeonDepartingMember(session.CharacterId, session, ended)]), cancellationToken).ConfigureAwait(false);
        }

        if (partyExecution is { Result.Succeeded: true })
        {
            await ProjectPartyAsync(
                partyExecution.Result.Notifications,
                partyExecution.Recipients,
                cancellationToken).ConfigureAwait(false);
        }
        logger.LogInformation(
            "Give up game {ConnectionId} character={CharacterId}: run ended={Ended}",
            context.Connection.ConnectionId,
            session.CharacterId.Value,
            ended);

        await outbox.RegisterExplicitAsync(
            context.Connection.ConnectionId,
            new GameExplicitMessageDelivery([new GiveUpGameResponse()], []),
            cancellationToken).ConfigureAwait(false);
        if (currentRun?.Layout.Mode is DungeonRunMode.Guardian)
            await GuardianAltar.GuardianAltarProjection.RestoreInventoryAsync(session, sessions, currentViews, currentState, outbox, cancellationToken).ConfigureAwait(false);
        var returned = await ReturnTownAsync(
            [new TownAreaEntry(session, result, position, ProjectWeaknessBeforeTown: true)],
            cancellationToken).ConfigureAwait(false);
        if (ended && returned > 0 && currentRun?.ModeState is DungeonRunModeState.YundyRun { RewardSlots.IsEmpty: false } yundy)
            _ = await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                new ItemDeliveryRefresh(yundy.RewardSlots, clock.GetUtcNow()), cancellationToken)
                .ConfigureAwait(false);
    }
}
