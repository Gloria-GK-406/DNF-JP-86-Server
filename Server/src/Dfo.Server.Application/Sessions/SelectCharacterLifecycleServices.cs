using Microsoft.Extensions.Logging;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Raids;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Sessions;

/// <summary>
/// Exact cleanup completed with one or more failures after its notification targets were resolved.
/// The plan remains deliverable so a cleanup failure does not silently suppress peer state changes.
/// </summary>
public sealed class SelectedSessionCleanupFailure(
    SelectedSessionCleanupNotificationPlan notificationPlan,
    IReadOnlyCollection<Exception> failures)
    : AggregateException("Selected-session cleanup completed with failures.", failures)
{
    public SelectedSessionCleanupNotificationPlan NotificationPlan { get; } = notificationPlan;
}

internal sealed class SelectedSessionCleanupService(
    ISelectedSessionDomainService sessions,
    ICharacterContainerDomainService containers,
    ITownAreaDomainService townAreas,
    IExpertStoreDomainService expertStores,
    IPvpLobbyDomainService pvp,
    IEnumerable<ISelectedSessionPositionPersistence> positionPersistence,
    IOnlineCharacterRuntimeDomainService runtime,
    IChannelEntryDomainService channels,
    IPartyService parties,
    IDungeonRunDepartureDomainService dungeonRuns,
    IEnumerable<IDungeonRunParticipantDepartureSink> dungeonDepartures,
    DomainTransactionScope transactions,
    ICreatureRuntimeDomainService creatures,
    IIllusionTowerDomainService illusionTower,
    IEnumerable<IIllusionTowerDepartureSink> illusionTowerDepartures,
    Dfo.Server.Abstractions.Marriage.IMarriageHousingSessionDomainService housing,
    Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService bossTower,
    IEnumerable<Dfo.Server.Abstractions.World.BossTower.IBossTowerDepartureSink> bossTowerDepartures,
    Dfo.Server.Abstractions.Chat.IChatConversationDomainService conversations,
    Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService relations,
    ICharacterIdentityQueryDomainService identities,
    IPvpRoomDomainService pvpRooms,
    IPvpSettlementDomainService pvpSettlement,
    IEnumerable<IPvpRoomDepartureSink> pvpDepartures,
    ILogger<SelectedSessionCleanupService> logger,
    IAntonRaidDomainService raids,
    IGuildMembershipQueryDomainService guilds) : ISelectedSessionCleanupDomainService
{
    public IReadOnlySet<SelectedSessionIdentity> AffectedSessions(SelectedSessionIdentity session)
    {
        var affected = new HashSet<SelectedSessionIdentity> { session };
        // A tower departure settles the members it leaves behind, so they are inside its footprint.
        foreach (var tower in new ITowerRunSnapshot?[] { illusionTower?.Find(session), bossTower?.Find(session) })
            if (tower is not null) affected.UnionWith(tower.Members.Select(member => member.Session));
        // A duel room departure can end the battle, settle it or hand the room on, all of which its other members see.
        if (SeatedRoom(session) is { } room) affected.UnionWith(room.Members.Select(member => member.Member.Session));
        return affected;
    }

    public async ValueTask<SelectedSessionCleanupNotificationPlan> CleanupAsync(
        SelectedSessionIdentity session, bool includeOwner, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        var failures = new List<Exception>();
        var currentMember = townAreas.Find(session.CharacterId);
        var audience = new List<SelectedSessionIdentity>();
        var peerNotices = new List<SelectedSessionCleanupNotice>();
        var required = new List<SelectedSessionCleanupNotice>();
        SelectedSessionExpertStoreDeparture? expertStoreDeparture = null;
        var partyNotifications = PartyNotificationPlan.Empty;
        var partyRecipients = PartyNotificationRecipientPlan.Empty;
        IReadOnlyList<Dfo.Server.Data.Chat.ChatConversationDeparture> conversationDepartures = [];
        SelectedSessionFriendDeparture? friendDeparture = null;
        GuildPresenceAudience? guildDeparture = null;
        AntonRaidRecruitmentChange? raidDeparture = null;
        var ownsSelectedCharacter = sessions.StandingOf(session) is not null;
        if (currentMember is not null && currentMember.Session == session)
        {
            // Preserve the exact peer generations this area snapshot was built from. Reducing
            // them to character IDs would let a replacement on another listener receive this
            // departure after the old presence was sampled.
            //
            // Asked here rather than at the moment of sending, because the presence record this
            // departure is leaving is withdrawn a few statements below: resolving the area later
            // would be asking about a different moment.
            audience.AddRange(TownPeers(currentMember.Area, session));
            if (audience.Count > 0)
                peerNotices.Add(new SelectedSessionCleanupNotice(
                    SelectedSessionCleanupNoticeKind.TownDeparture, session.WireUserId));
        }

        // Every mutation is exact and isolated; a stale session can attempt all safely.
        //
        // Only a session that entered the world has a position of its own to store, and whether
        // its channel keeps positions is the channel's answer, not something kept beside the
        // session. Neither may be borrowed from a replaced session.
        if (runtime.PositionOf(session) is { } standing)
        {
            var persists = false;
            await RunAsync(async () => persists = !(await channels.ResolveAsync(
                session.ListenerPort, CancellationToken.None).ConfigureAwait(false)).IsTransient);
            if (persists)
            {
                var persistence = positionPersistence.SingleOrDefault();
                if (persistence is null)
                    failures.Add(new InvalidOperationException(
                        "Selected-session position persistence is unavailable."));
                else
                    await RunAsync(() => SettleStepAsync(() => persistence.PersistAsync(
                        session.AccountId, session.CharacterId, standing,
                        CancellationToken.None)));
            }
        }
        // Captured before the party cleanup below: the run is reached through the party.
        DungeonRunState? run = null;
        if (ownsSelectedCharacter)
        {
            await RunAsync(() => SettleStepAsync(() => creatures.LeaveAsync(session, CancellationToken.None)));
            run = dungeonRuns.Find(session.CharacterId);
        }
        // Raid owns its lease and releases the exact generation before dungeon departure.
        Run(() => { raidDeparture = raids.Disconnected(session); return raidDeparture is not null; });

        // Tower membership belongs to the exact selected-session generation. It must be released
        // even after that generation has already lost the selected-session directory race.
        if (illusionTower.Find(session) is { } towerRun)
        {
            TowerActionResult? towerDeparture = null;
            await RunAsync(() => SettleStepAsync(async () =>
            {
                towerDeparture = await illusionTower.LeaveAsync(
                    new TowerActionContext(session, towerRun.RunId, towerRun.Room.Version),
                    disconnected: true, footprint, CancellationToken.None).ConfigureAwait(false);
            }));
            if (towerDeparture is { Changed: true } departed)
            {
                foreach (var sink in illusionTowerDepartures)
                    await RunAsync(() => sink.DepartedAsync(departed, CancellationToken.None));
            }
        }

        if (bossTower.Find(session) is { } bossRun)
        {
            Dfo.Server.Abstractions.World.BossTower.BossTowerActionResult? bossDeparture = null;
            await RunAsync(() => SettleStepAsync(async () => bossDeparture = await bossTower.LeaveAsync(
                new(session, bossRun.RunId, bossRun.Room.Version), true, footprint, CancellationToken.None).ConfigureAwait(false)));
            if (bossDeparture is { Changed: true } departed)
                foreach (var sink in bossTowerDepartures)
                    await RunAsync(() => sink.DepartedAsync(departed, CancellationToken.None));
        }

        if (ownsSelectedCharacter)
        {
            Run(() =>
            {
                var partyCleanup = parties.CleanupCharacter(session.CharacterId);
                if (partyCleanup.Succeeded)
                {
                    partyNotifications = partyCleanup.Notifications;
                    partyRecipients = CapturePartyRecipients(partyNotifications);
                }
                return partyCleanup.Succeeded;
            });
            // The run's members are its party's: having left the party, the character's part of
            // the run ends, or the whole run when nobody else is left in it.
            if (run is not null)
            {
                var raidRun = run.Layout.Mode is DungeonRunMode.AntonRaid ? new AntonRaidMemberDeparture(run.RunId, session) : null;
                if (raidRun is not null)
                    Run(() => { raids.QueueMemberDeparture(raidRun); return true; });
                var ended = false;
                await RunAsync(() => SettleStepAsync(async () => { ended = await dungeonRuns.EndAsync(session.CharacterId, run.RunId).ConfigureAwait(false); }));
                if (ended)
                {
                    foreach (var departure in dungeonDepartures)
                    {
                        Run(() =>
                        {
                            departure.ParticipantDeparted(run.RunId, session.CharacterId);
                            return true;
                        });
                    }
                    if (raidRun is not null)
                        Run(() => raids.CompleteMemberDeparture(raidRun));
                }
            }
        }
        Run(() =>
        {
            if (expertStores.CloseOwned(session) is not { } closure)
                return false;
            var store = closure.Store;
            var closed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, store.Owner.WireUserId);
            var inStoreArea = currentMember is { } member && member.Session == session && member.Area == store.Area;
            if (includeOwner)
                required.Add(closed);
            if (inStoreArea && audience.Count > 0)
                peerNotices.Insert(0, closed);

            // Town peers already receive the close in their departure batch. A visitor that is
            // outside that batch still needs its store window closed on the original session.
            var otherRecipients = inStoreArea
                ? closure.Visitors.Except(audience)
                : closure.Visitors.Union(TownPeers(store.Area, store.Owner));
            var exact = otherRecipients.Where(visitor => visitor != store.Owner && sessions.IsInWorld(visitor)).ToArray();
            if (exact.Length > 0)
                expertStoreDeparture = new(closed, exact);
            return true;
        });
        Run(() => { housing.CloseExact(session); return true; });
        Run(() => pvp.ClearReadyExact(session));
        if (SeatedRoom(session) is not null)
            await RunAsync(() => DepartRoomAsync(session));
        // Every conversation window this session had open closes with it. Whom to tell is asked now,
        // while the sessions the other members opened their windows on can still be compared.
        Run(() =>
        {
            conversationDepartures = [.. conversations.EndAllOf(session).Where(departure =>
                sessions.TryGetInWorld(departure.Remaining.CharacterId, out var remaining)
                && remaining == departure.Remaining.Session)];
            return true;
        });
        // Who keeps this character as a friend, and its name, are read while the session is still held:
        // the plan is delivered after the session is gone. Only a session that entered the world was
        // announced online, so only its end is announced. A failed read costs that notice and nothing
        // else: it is not a cleanup failure, which would make return to selection close the connection
        // and a replacing selection roll back the steps above. It is logged here instead.
        if (sessions.StandingOf(session) is { Phase: SelectedSessionPhase.InWorld })
        {
            try
            {
                friendDeparture = await ReadFriendDepartureAsync(session).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Friend departure notice dropped for character {Character}: reading its friends failed",
                    session.CharacterId.Value);
            }

            try
            {
                var character = session.CharacterId;
                if (!sessions.TryGetInWorld(character, out var current) || current == session)
                {
                    var roster = await guilds.ReadRosterEntriesAsync(character, CancellationToken.None).ConfigureAwait(false);
                    guildDeparture = GuildPresenceAudience.FromRoster(character, roster);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Guild departure notice dropped for character {Character}: reading its guild failed",
                    session.CharacterId.Value);
            }
        }
        // Position and its place in a town area, vitals, cooldowns and the spirit potion go together,
        // and only if this session still owns them: a successor that has already begun keeps its own.
        Run(() => runtime.EndExact(session));
        Run(() => sessions.ReleaseExact(session));

        // After the selection is gone: a character that already re-entered on another
        // connection owns the registration now, and dropping it would unbind a live session.
        Run(() =>
        {
            if (sessions.FindByCharacter(session.CharacterId) is null)
                containers.Clear(session.CharacterId);
            return true;
        });
        var notificationPlan = new SelectedSessionCleanupNotificationPlan(
            session.ConnectionId,
            required,
            audience,
            peerNotices,
            partyNotifications,
            partyRecipients)
        {
            ConversationDepartures = conversationDepartures,
            FriendDeparture = friendDeparture,
            GuildDeparture = guildDeparture,
            RaidDeparture = raidDeparture,
            ExpertStoreDeparture = expertStoreDeparture,
        };
        if (failures.Count != 0)
            throw new SelectedSessionCleanupFailure(notificationPlan, failures);
        return notificationPlan;

        void Run(Func<bool> action)
        {
            try { _ = action(); }
            catch (Exception error) { failures.Add(error); }
        }


        async ValueTask RunAsync(Func<ValueTask> action)
        {
            try { await action().ConfigureAwait(false); }
            catch (Exception error) { failures.Add(error); }
        }
    }

    private IEnumerable<SelectedSessionIdentity> TownPeers(TownAreaKey area, SelectedSessionIdentity leaving)
    {
        foreach (var member in townAreas.Find(area)?.Members ?? [])
        {
            if (member.CharacterId != leaving.CharacterId && member.SharesTownPresence && sessions.IsInWorld(member.Session))
                yield return member.Session;
        }
    }

    /// <summary>The duel room this exact session holds a seat in, or null.</summary>
    private PvpRoomSnapshot? SeatedRoom(SelectedSessionIdentity session) =>
        pvpRooms.FindSeated(session.CharacterId) is { } room && room.SeatOf(session.CharacterId) is { } seat
            && room.Seats[seat] is PvpSeat.Taken taken && taken.Session == session
            ? room : null;

    /// <summary>
    /// The session leaves its duel room. The departure reaches its sinks only once it has committed, and never
    /// when the caller's transaction it joined rolls back.
    /// </summary>
    /// <remarks>
    /// Leaving and settling are separate steps: a settlement that fails must not take the departure back with it
    /// and leave a seat held by a session that is gone. Alone (a disconnect), the departure commits first and a
    /// battle nobody is left to acknowledge is then settled in a step of its own; a failed settlement is left to the
    /// deadline scheduler, which the departure already made it due for. Inside a caller's transaction (a replacing
    /// selection) only the departure joins it, and the scheduler settles right after that commit.
    /// <para>
    /// Once the departure has committed it is handed to every sink whatever the settlement did: a settlement whose
    /// outcome is unknown hands it over as none, and is thrown afterwards. Each sink is on its own, so one that
    /// fails neither keeps the others from the departure nor hides the settlement's own failure.
    /// </para>
    /// </remarks>
    private async ValueTask DepartRoomAsync(SelectedSessionIdentity session)
    {
        if (transactions.Current is { } outer)
        {
            if (await pvpRooms.DepartAsync(session, PvpDepartureReason.Disconnected, CancellationToken.None).ConfigureAwait(false)
                is not PvpRoomOutcome.Changed joined)
                return;
            foreach (var sink in pvpDepartures)
                outer.RegisterAfterCommit(new object(), token => sink.DepartedAsync(joined, null, token));
            return;
        }

        PvpRoomOutcome.Changed? departure = null;
        await SettleStepAsync(async () => departure = await pvpRooms.DepartAsync(
            session, PvpDepartureReason.Disconnected, CancellationToken.None).ConfigureAwait(false) as PvpRoomOutcome.Changed);
        if (departure is null) return;
        PvpSettlementOutcome? settled = null;
        Exception? unsettled = null;
        if (departure.SettlementDue is { } match)
        {
            try
            {
                await SettleStepAsync(async () =>
                    settled = await pvpSettlement.SettleAsync(match, CancellationToken.None).ConfigureAwait(false));
            }
            catch (Exception error) when (error is not OperationCanceledException
                && !Dfo.Server.Abstractions.Transactions.TransactionOutcomeUncertainException.Contains(error))
            {
                settled = null;
                logger.LogWarning(error, "Duel battle {Match} could not be settled when character {Character} left; the deadline scheduler retries it",
                    match.Value, session.CharacterId.Value);
            }
            catch (Exception error)
            {
                // Whether it committed is unknown: the departure goes out as unsettled, and the scheduler finds the
                // battle settled or still waiting.
                settled = null;
                unsettled = error;
            }
        }

        var failures = new List<Exception>();
        foreach (var sink in pvpDepartures)
        {
            try
            {
                await sink.DepartedAsync(departure, settled, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Duel departure sink {Sink} failed for character {Character}", sink.GetType().Name,
                    session.CharacterId.Value);
                failures.Add(error);
            }
        }
        if (unsettled is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(unsettled);
        if (failures.Count == 1) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failures[0]);
        if (failures.Count > 1) throw new AggregateException(failures);
    }

    /// <summary>The leaver's friends in the world, with its name, or nothing when there is nobody to tell.</summary>
    /// <remarks>
    /// The character's own successor session, when one is already in the world, has announced it
    /// online; telling its friends it left would contradict that, so this session says nothing.
    /// </remarks>
    private async ValueTask<SelectedSessionFriendDeparture?> ReadFriendDepartureAsync(SelectedSessionIdentity session)
    {
        var character = session.CharacterId;
        if (sessions.TryGetInWorld(character, out var current) && current != session) return null;
        var keepers = await relations.ObserversOfAsync(character,
            Dfo.Server.Abstractions.Relations.CharacterRelationKind.Friend, CancellationToken.None).ConfigureAwait(false);
        CharacterId[] observers = [.. keepers.Where(observer => observer != character && sessions.TryGetInWorld(observer, out _)).Distinct()];
        var recent = await relations.ObserversOfAsync(character,
            Dfo.Server.Abstractions.Relations.CharacterRelationKind.RecentPartner, CancellationToken.None).ConfigureAwait(false);
        CharacterId[] recentObservers = [.. recent.Where(observer => observer != character && sessions.TryGetInWorld(observer, out _)).Distinct()];
        if (observers.Length == 0 && recentObservers.Length == 0) return null;
        return (await identities.ReadAsync([character], CancellationToken.None).ConfigureAwait(false))
            .TryGetValue(character, out var identity)
            ? new SelectedSessionFriendDeparture(character, identity.Name, observers) { RecentPartnerObservers = recentObservers }
            : null;
    }

    /// <summary>Settles one durable cleanup step inside the caller's unit, or alone when there is none.</summary>
    /// <remarks>
    /// Teardown is not a command, so a disconnect reaches here with no boundary open. Each step then
    /// settles on its own, so a failure in one never undoes another; the boundary is this cleanup's
    /// to open, not the domain services' it calls.
    /// </remarks>
    private async ValueTask SettleStepAsync(Func<ValueTask> step)
    {
        if (transactions.Current is not null)
        {
            await step().ConfigureAwait(false);
            return;
        }
        await using var lease = transactions.Begin();
        await step().ConfigureAwait(false);
        await lease.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private PartyNotificationRecipientPlan CapturePartyRecipients(PartyNotificationPlan plan)
    {
        var characterIds = new HashSet<CharacterId>(plan.ClearAudience);
        if (plan.Snapshot is { } snapshot)
            characterIds.UnionWith(snapshot.Members.Select(member => member.CharacterId));
        if (plan.Invitation is { } invitation)
            characterIds.Add(invitation.TargetCharacterId);
        if (plan.Acceptance is { } acceptance)
        {
            characterIds.Add(acceptance.InviterCharacterId);
            characterIds.Add(acceptance.InviteeCharacterId);
        }

        var characterRecipients = characterIds
            .Select(id => sessions.TryGetInWorld(id, out var inWorld) ? inWorld : null)
            .OfType<SelectedSessionIdentity>()
            .Distinct()
            .ToArray();
        var scopes = new[]
            {
                plan.DirectoryChange?.Previous,
                plan.DirectoryChange?.Current,
            }
            .Where(scope => scope is not null)
            .Cast<PartyDirectoryScope>()
            .Distinct()
            .Select(scope => new PartyDirectoryRecipientGroup(
                scope,
                (townAreas.Find(new TownAreaKey(
                         scope.ChannelId,
                         scope.TownId,
                         scope.AreaId, scope.Instance))?.Members ?? [])
                    .Select(item => item.SharesTownPresence
                        && sessions.TryGetInWorld(item.CharacterId, out var exact)
                        && item.Session == exact ? exact : null)
                    .OfType<SelectedSessionIdentity>()
                    .Distinct()
                    .ToArray()))
            .ToArray();
        return new PartyNotificationRecipientPlan(characterRecipients, scopes);
    }
}

internal sealed class SelectCharacterSessionEntryService(
    ISelectedSessionDomainService sessions,
    ISelectedCharacterCurrentViewDomainService currentViews,
    ITownAreaDomainService townAreas,
    IPvpLobbyDomainService pvp,
    IPvpRoomQueryDomainService pvpRooms,
    IOnlineCharacterRuntimeDomainService runtime,
    ICreatureRuntimeDomainService creatures) : ISelectCharacterSessionEntryDomainService
{
    public async ValueTask<TownParticipantPublicationPlan?> PlanTownPublicationAsync(
        SelectedSessionIdentity session, SelectCharacterResult result,
        CancellationToken cancellationToken)
    {
        var position = runtime.PositionOf(session)
            ?? throw new InvalidDataException("The published town position is unavailable.");
        var current = townAreas.Find(session.CharacterId);
        if (current is null || current.Session != session || !current.SharesTownPresence)
            return null;
        var occupants = townAreas.Find(current.Area)?.Members
            .Where(member => member.SharesTownPresence
                && member.CharacterId != session.CharacterId)
            .ToArray() ?? [];
        if (occupants.Length == 0)
            return null;

        var existing = new List<TownParticipantEntryState>(occupants.Length);
        var audience = new List<SelectedSessionIdentity>(occupants.Length);
        foreach (var occupant in occupants)
        {
            if (!sessions.TryGetInWorld(occupant.CharacterId, out var owner))
                continue;
            var otherResult = await currentViews.TryLoadAsync(owner, cancellationToken).ConfigureAwait(false);
            if (occupant.Session != owner || otherResult is null)
            {
                continue;
            }

            existing.Add(CreateTownParticipant(otherResult, occupant.Position));
            audience.Add(owner);
        }

        if (existing.Count == 0)
            return null;

        return new TownParticipantPublicationPlan(
            audience,
            new TownPresenceSynchronizationState(
                position.TownId,
                position.AreaId,
                CreateTownParticipant(result, position),
                existing));
    }

    public async ValueTask<PvpLobbySynchronizationState?> PlanPvpAsync(
        SelectedSessionIdentity session, SelectCharacterResult result,
        CancellationToken cancellationToken)
    {
        var lobby = result.Session.Adjacent.PvpLobby;
        if (lobby is null) return null;
        var identities = new List<PvpParticipantEntryState>();
        foreach (var value in pvp.ReadyOn(session.ListenerPort, session.CharacterId))
        {
            // Someone else's connection going away is not a reason for this entry to fail: a
            // participant who is no longer in the world is left out of the lobby this one sees.
            SelectedSessionIdentity? owner = value.Session is { } exact
                ? sessions.IsInWorld(exact) ? exact : null
                : sessions.TryGetInWorld(value.CharacterId, out var found) ? found : null;
            if (owner is null
                || await currentViews.TryLoadAsync(owner, cancellationToken).ConfigureAwait(false) is not { } current)
                continue;
            identities.Add(CreatePvpParticipant(current));
        }
        // Read again rather than taken from the adjacent state: the lobby snapshot is sent now, and a room
        // committed or gone since the adjacent state was composed would otherwise be shown wrongly.
        var rooms = pvpRooms.RoomsOn(session.ListenerPort).Select(PvpRoomLobbyView.Of).ToArray();
        return new PvpLobbySynchronizationState(
            identities, rooms, CreatePvpParticipant(result));
    }

    /// <summary>Which characters should hear that this one has joined them.</summary>
    /// <remarks>
    /// It says who, and stops. Working out which connection each of them is on used to happen
    /// here, and it is the reason this service was ever handed the session directory: a service
    /// about lobbies had to know what a socket was in order to name three people. That question
    /// now has one place to live, and it is not this one.
    /// </remarks>
    public PvpParticipantPublicationPlan PlanPvpPublication(
        SelectedSessionIdentity session, SelectCharacterResult result) =>
        new(
            [.. pvp.ReadyOn(session.ListenerPort, session.CharacterId)
                .Select(value => value.CharacterId)],
            CreatePvpParticipant(result));

    /// <remarks>
    /// The selection has already entered the world; this begins what the character is like while
    /// it is there. The entry result remains a one-shot message-building value.
    /// </remarks>
    public void Publish(SelectedSessionIdentity session, SelectCharacterResult result)
    {
        if (!sessions.IsSelected(session))
            throw new InvalidOperationException("Cannot publish a replaced selection.");
        creatures.Enter(session);
        var position = result.Character.Position;
        runtime.Begin(
            session,
            new TownAreaKey(result.World.Channel.ChannelId, position.TownId, position.AreaId),
            position,
            result.World.Channel.Spawn.SharesTownPresence,
            checked((byte)Math.Clamp(result.CharacterEntry.Public.DerivedStats.CurrentHpMpPercent, 0, 100)));
    }

    public void MarkPvpReady(SelectedSessionIdentity session, SelectCharacterResult result)
    {
        if (result.Session.Adjacent.PvpLobby is null)
            throw new InvalidOperationException("PvP readiness does not apply to this session.");
        pvp.MarkReady(new PvpLobbyParticipant(session.CharacterId, session.ListenerPort, session));
    }

    private static PvpParticipantEntryState CreatePvpParticipant(SelectCharacterResult result)
    {
        var equipment = result.CharacterInventory.Containers
            .SingleOrDefault(value =>
                value.ContainerType == Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)
            ?.Items ?? [];
        return new PvpParticipantEntryState(
            result.Character,
            result.CharacterEntry.Public,
            equipment,
            result.CharacterEntry.Features.Pets);
    }

    private static TownParticipantEntryState CreateTownParticipant(
        SelectCharacterResult result,
        CharacterPositionState position)
    {
        var equipment = result.CharacterInventory.Containers
            .SingleOrDefault(value =>
                value.ContainerType == Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)
            ?.Items ?? [];
        var spawn = result.World.Channel.Spawn with
        {
            TownId = position.TownId,
            AreaId = position.AreaId,
            X = position.X,
            Y = position.Y,
            Direction = position.Direction,
        };
        return new TownParticipantEntryState(
            result.Character,
            result.CharacterEntry.Public,
            equipment,
            result.CharacterEntry.Features.Pets,
            spawn);
    }
}
