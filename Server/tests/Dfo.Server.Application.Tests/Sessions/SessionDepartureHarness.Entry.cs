using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// The selection entry's conditional branches: which channel it enters on, whether the character is in a guild, and
/// what each fixed answer of the selection's domain stages changes. <see cref="Plain"/> is the selection every
/// departure case drives.
/// </summary>
internal sealed record SessionEntryOptions
{
    public static SessionEntryOptions Plain { get; } = new();

    /// <summary>
    /// The kind of channel the connection resolves to. A duel channel gives the entry a duel lobby; the total-match duel
    /// channel also allows candidate and daily-mission projections.
    /// </summary>
    public ChannelEntryKind Channel { get; init; } = ChannelEntryKind.General;

    /// <summary>
    /// When set, the selected character is a guild member and these sessions are the other members of its guild:
    /// they hear its arrival, and its attendance panel lists them.
    /// </summary>
    public IReadOnlyList<SelectedSessionIdentity>? GuildMates { get; init; }

    /// <summary>
    /// Whether recording the guild member's attendance changes anything. When it does not, neither the daily nor the
    /// monthly attendance reports a change.
    /// </summary>
    public bool GuildAttendanceChanged { get; init; } = true;

    /// <summary>The quest synchronization changes the accepted quests.</summary>
    public bool QuestChange { get; init; }

    /// <summary>The pet entry revives a pet.</summary>
    public bool PetRevival { get; init; }

    /// <summary>The daily refill commits a bag change.</summary>
    public bool RefillCommits { get; init; }

    /// <summary>The character's mood; non-zero puts its public state after the roster.</summary>
    public int Mood { get; init; }

    /// <summary>Whether frames after the completion marker are sent (<c>SelectCharacterDeliveryOptions</c>).</summary>
    public bool TailFrames { get; init; } = true;

    /// <summary>The SAO tower has a current floor to report.</summary>
    public bool SaoProgress { get; init; }

    /// <summary>The account has a growth capsule gauge.</summary>
    public bool GrowthCapsule { get; init; }

    /// <summary>The lottery counter experiment is enabled.</summary>
    public bool LotteryCounter { get; init; }

    /// <summary>The account's total-match team names the selected character its representative.</summary>
    public bool TotalMatchRepresentative { get; init; }

    /// <summary>A representative switch is pending for this roster index, so the roster is not refreshed.</summary>
    public bool RepresentativeSwitchPending { get; init; }

    /// <summary>
    /// The entry batch is the production one (<c>SelectedCharacterStateMessageFactoryService</c>) instead of the single
    /// stand-in frame the departure cases read past.
    /// </summary>
    public bool RealEntryBatch { get; init; }

    /// <summary>
    /// The character has a career-change record, NPC favor and a guild attribute bonus: the entry batch carries the frame
    /// each of them adds.
    /// </summary>
    public bool FeatureEntryFrames { get; init; }

    /// <summary>The Dark Elf ruins selection has a dungeon to offer, so its selection frames are sent.</summary>
    public bool RuinsSelection { get; init; }

    /// <summary>The online ticket refills registered, by name, in their selection order.</summary>
    public IReadOnlyList<string> TicketRefills { get; init; } = [];

    /// <summary>
    /// The entry's durable writes are made where production makes them, inside their transactions: the preparation
    /// stores the spawn (<see cref="SessionDepartureHarness.Positions"/>) and the inventory lease binds the character's
    /// container (<see cref="SessionDepartureHarness.Containers"/>); contract puppets, housing, the daily refill, ruins
    /// recovery, each ticket refill and the quest synchronization each enlist one write, whose commit or rollback is kept in
    /// <see cref="SessionDepartureHarness.EntryCommits"/>.
    /// </summary>
    public bool DurableEntryWrites { get; init; }

    public ISelectCharacterSpawnDomainService? Spawn { get; init; }
    public ISelectCharacterEntryInventoryDomainService? Inventory { get; init; }

    /// <summary>
    /// The domain write recorded under this label (<c>puppets</c>, <c>housing</c>, <c>refill</c>, <c>ruins-recover</c>,
    /// <c>ticket:NAME</c> or <c>quest</c>) is made and then fails with <see cref="InjectedEntryFailure"/>.
    /// </summary>
    public string? FailAt { get; init; }
}

/// <summary>The failure <see cref="SessionEntryOptions.FailAt"/> injects into one of the entry's domain writes.</summary>
internal sealed class InjectedEntryFailure(string stage) : Exception($"The entry's '{stage}' write failed.")
{
    public string Stage { get; } = stage;
}

/// <summary>How far a selection got before it stopped, for a session built without the selection command.</summary>
internal enum HalfEntry
{
    /// <summary>Selected and its containers bound; it has not entered the world.</summary>
    Selected,

    /// <summary>Entered the world and published: it stands in its spawn area with its runtime begun.</summary>
    Published,

    /// <summary>Published on a duel channel and marked ready in the duel lobby.</summary>
    PublishedReadyToDuel,
}

internal sealed partial class SessionDepartureHarness
{
    /// <summary>The guild every guild member in these worlds belongs to.</summary>
    public static readonly GuildId EntryGuild = new(5);

    /// <summary>What the selection's domain stand-ins were asked to do, in call order.</summary>
    public List<string> EntryLedger { get; } = [];

    /// <summary>
    /// With <see cref="SessionEntryOptions.DurableEntryWrites"/>, the entry writes whose transactions committed and
    /// those whose transactions rolled back, by ledger label, in the order each was decided.
    /// </summary>
    public EntryWriteOutcomes EntryCommits { get; } = new();

    /// <summary>The options of the selection running now; the domain stand-ins read them when they are called.</summary>
    private SessionEntryOptions entryOptions = SessionEntryOptions.Plain;

    /// <summary>The bag change a refill that topped the character up commits.</summary>
    private static readonly CommittedInventoryUpdateState RefillCommit = new(
        InventoryContainerType.Main,
        [new InventoryItemState(null, 3, StackableItemCore.Create(2, 1001, 1))],
        DateTimeOffset.UnixEpoch);

    /// <summary>The prepared entry with the options' character facts applied.</summary>
    private static SelectCharacterResult Shape(SelectCharacterResult result, SessionEntryOptions options)
    {
        if (options.Mood != 0)
        {
            var publicState = result.CharacterEntry.Public;
            result = result with
            {
                CharacterEntry = result.CharacterEntry with
                {
                    Public = publicState with
                    {
                        Condition = publicState.Condition with { MoodValue = options.Mood },
                        Identity = new CharacterPublicIdentityEntryState(0, 0, 0),
                    },
                },
            };
        }
        if (options.GuildMates is not null)
            result = result with
            {
                CharacterEntry = result.CharacterEntry with
                {
                    GuildMember = new GuildMember(EntryGuild, SelectedCharacter, true, DateTimeOffset.UnixEpoch),
                },
            };
        if (options.RealEntryBatch)
            result = Encodable(result);
        if (options.FeatureEntryFrames)
            result = result with
            {
                Character = result.Character with { CareerChange = new CharacterCareerChangeState(1, 30) },
                NpcFavor = [new NpcFavorSnapshotEntry(1, 10, 0)],
                CharacterEntry = result.CharacterEntry with
                {
                    Public = result.CharacterEntry.Public with { GuildAttributes = [new GuildAttributeBonus(100, 1, 1, 1, 1)] },
                },
            };
        if (IsDuel(options.Channel))
            result = result with
            {
                Session = result.Session with
                {
                    Adjacent = result.Session.Adjacent with { PvpLobby = PvpLobbyEntryState.Empty },
                },
            };
        return result;
    }

    /// <summary>
    /// The lifecycle entry with the fixed-count collections the production entry batch requires: five title-book
    /// categories, three daily schedules and the four character containers it snapshots, each empty, and a public
    /// identity.
    /// </summary>
    private static SelectCharacterResult Encodable(SelectCharacterResult result)
    {
        var entry = result.CharacterEntry;
        var containers = result.CharacterInventory.Containers;
        InventoryContainerType[] snapshotted =
            [InventoryContainerType.Main, InventoryContainerType.Avatar, InventoryContainerType.PersonalCargo, InventoryContainerType.Pet];
        return result with
        {
            CharacterInventory = result.CharacterInventory with
            {
                Containers =
                [
                    .. containers,
                    .. snapshotted.Where(type => containers.All(container => container.ContainerType != type))
                        .Select(type => new InventoryContainerState(type, 0, [])),
                ],
            },
            CharacterEntry = entry with
            {
                Public = entry.Public with { Identity = entry.Public.Identity ?? new CharacterPublicIdentityEntryState(0, 0, 0) },
                Features = entry.Features with
                {
                    Collections = entry.Features.Collections with
                    {
                        TitleBooks = [.. Enumerable.Range(0, 5).Select(category =>
                            new CharacterTitleBookCategoryState((byte)category, 1, 0, []))],
                    },
                },
                Progression = entry.Progression with
                {
                    ScheduleCompatibility = [.. Enumerable.Range(0, 3).Select(slot =>
                        new CharacterScheduleCompatibilityState((byte)slot, 0, 0, 0, 0))],
                },
            },
        };
    }

    private static bool IsDuel(ChannelEntryKind kind) => new ChannelEntryIdentity(0, 0, kind).IsPvp;

    /// <summary>
    /// The stand-ins behind the entry's optional work. Each answers what the options ask for and records the domain
    /// writes and reads the entry makes of it; with <see cref="SessionEntryOptions.Plain"/> they answer as the empty
    /// component world does.
    /// </summary>
    private object[] EntryStandIns(SessionEntryOptions options)
    {
        var standIns = new List<object>
        {
            Ruins(options.RuinsSelection),
            Recording<ISaoTowerDomainService>(nameof(ISaoTowerDomainService.ReadStatusAsync), "sao",
                ValueTask.FromResult(options.SaoProgress ? new SaoTowerProgress("S1", 2, 7, 1) : null)),
            Recording<IExperienceCapsuleDomainService>(nameof(IExperienceCapsuleDomainService.ReadAsync), "growth-capsule",
                ValueTask.FromResult<uint?>(options.GrowthCapsule ? 1234u : null)),
            options.TicketRefills.Select((name, order) => new OnlineTicketRefillRegistration($"{name}.ticket-refill.online",
                order, $"RefillOnline{name}Ticket", Recording<IOnlineTicketRefillDomainService>(
                    nameof(IOnlineTicketRefillDomainService.RefillOnlineTicketAsync), $"ticket:{name}",
                    ValueTask.FromResult(true)))).ToArray(),
        };

        // Guild membership: the roster the arrival is announced to, the attendance and contribution it records, and
        // the panels it reads afterwards.
        var members = options.GuildMates is { } mates ? [SelectedCharacter, .. mates.Select(mate => mate.CharacterId)]
            : Array.Empty<CharacterId>();
        if (options.GuildMates is { } guildMates)
            guildRosters[SelectedCharacter] =
            [
                new(new(EntryGuild, SelectedCharacter, true, DateTimeOffset.UnixEpoch), SelectingAccount, "selected"u8.ToArray(),
                    30, 0, 0),
                .. guildMates.Select(mate => new GuildRosterEntry(new(EntryGuild, mate.CharacterId, false, DateTimeOffset.UnixEpoch),
                    mate.AccountId, "mate"u8.ToArray(), 30, 0, 0)),
            ];
        standIns.AddRange(
        [
            Recording<IGuildAttendanceDomainService>(nameof(IGuildAttendanceDomainService.RecordAttendanceAsync), "attendance",
                ValueTask.FromResult(options.GuildAttendanceChanged)),
            Recording<IGuildMonthlyContributionDomainService>(nameof(IGuildMonthlyContributionDomainService.RecordAttendanceAsync),
                "monthly-attendance", ValueTask.FromResult(false)),
            Recording<IGuildOverviewDomainService>(nameof(IGuildOverviewDomainService.ReadAsync), "guild-panel",
                ValueTask.FromResult<GuildOverview?>(new GuildOverview(new Guild(EntryGuild, "guild", "", 1),
                    [.. members.Select(member => new GuildMember(EntryGuild, member, member == SelectedCharacter, DateTimeOffset.UnixEpoch))],
                    1, [], [], null, new GuildContributionTotals(new(0, 0), new Dictionary<CharacterId, GuildContributionAmounts>())))),
            Recording<IGuildContributionDomainService>(nameof(IGuildContributionDomainService.AwardDailyAsync), "contribution",
                ValueTask.FromResult<ItemDeliveryReceipt?>(new ItemDeliveryReceipt(
                    [new ItemDeliveryAddition(ProtocolAlgorithmFixture.Default<IBusinessItemContainer>(),
                        new BusinessSlot(BusinessInventorySpace.Consumable, 0), 1,
                        ItemSnapshot.FromCore(StackableItemCore.Create(2, 1001, 1), true))], [], 0))),
            Recording<IGuildDungeonDomainService>(nameof(IGuildDungeonDomainService.ReadAsync), "guild-dungeon",
                ValueTask.FromResult<GuildDungeonView?>(null)),
            Recording<IGuildVolunteerDomainService>(nameof(IGuildVolunteerDomainService.ReadAsync), "volunteers",
                ValueTask.FromResult(new GuildVolunteerPanel([SelectedCharacter], [], []))),
        ]);

        // The duel lobby's own reads.
        standIns.AddRange(
        [
            Recording<IPvpDailyMissionQueryDomainService>(nameof(IPvpDailyMissionQueryDomainService.CurrentAsync), "pvp-missions",
                ValueTask.FromResult<IReadOnlyList<PvpDailyMission>>([new PvpDailyMission(1, 0, 3)])),
            Recording<IPvpColosseumDomainService>(nameof(IPvpColosseumDomainService.ReadLobbyAsync), "colosseum",
                ValueTask.FromResult(new PvpColosseumLobbyState(null, null, 0, 0))),
            Recording<IPvpTotalMatchCandidateQueryDomainService>(nameof(IPvpTotalMatchCandidateQueryDomainService.ReadAsync),
                "total-match-candidates", ValueTask.FromResult<PvpTotalMatchLineup?>(new PvpTotalMatchLineup("team", []))),
        ]);
        if (options.TotalMatchRepresentative)
            standIns.Add(Answering<IPvpTotalMatchTeamDomainService>(nameof(IPvpTotalMatchTeamDomainService.ReadAsync),
                ValueTask.FromResult<PvpTotalMatchTeamView?>(new PvpTotalMatchTeamView("team", [0, 1, 2], SelectedCharacter))));
        if (options.RepresentativeSwitchPending)
            standIns.Add(Answering<IPvpTotalMatchRepresentativeSwitchDomainService>(
                nameof(IPvpTotalMatchRepresentativeSwitchDomainService.Consume), true));
        if (options.LotteryCounter)
            standIns.Add(new LotteryCounterExperimentOptions(true, 3, 10));
        if (options.Channel != ChannelEntryKind.General)
            standIns.Add(new EntryChannel(options.Channel));
        return [.. standIns];
    }

    /// <summary>The duel room stand-in, which also answers the lobby's room list: none.</summary>
    private IPvpRoomQueryDomainService RoomsWithoutLobbyList() =>
        ProtocolAlgorithmFixture.Decorate<IPvpRoomQueryDomainService>(PvpRooms, (method, _) =>
            method.Name == nameof(IPvpRoomQueryDomainService.RoomsOn)
                ? (true, (IReadOnlyList<PvpRoomSnapshot>)[])
                : (false, null));

    /// <summary>The real session entry, with its publication and duel readiness recorded.</summary>
    private ISelectCharacterSessionEntryDomainService RecordingSessionEntry(ISelectCharacterSessionEntryDomainService entry) =>
        ProtocolAlgorithmFixture.Decorate(entry, (method, _) =>
        {
            if (method.Name == nameof(ISelectCharacterSessionEntryDomainService.Publish)) EntryLedger.Add("publish");
            if (method.Name == nameof(ISelectCharacterSessionEntryDomainService.MarkPvpReady)) EntryLedger.Add("pvp-ready");
            return (false, null);
        });

    /// <summary>A stand-in that answers <paramref name="name"/> with <paramref name="result"/> and records it as <paramref name="label"/>.</summary>
    private T Recording<T>(string name, string label, object? result) where T : class =>
        ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<T>(), (method, _) =>
        {
            if (method.Name != name) return (false, null);
            RecordWrite(label);
            return (true, result);
        });

    /// <summary>The labels whose calls are durable writes when <see cref="SessionEntryOptions.DurableEntryWrites"/> is set.</summary>
    private static bool IsDurableWrite(string label) =>
        label is "puppets" or "housing" or "refill" or "ruins-recover" or "quest" || label.StartsWith("ticket:", StringComparison.Ordinal);

    /// <summary>
    /// Records a stand-in's call in <see cref="EntryLedger"/>; when the options say so, also writes it inside the
    /// current transaction and then fails it.
    /// </summary>
    private void RecordWrite(string label)
    {
        EntryLedger.Add(label);
        if (entryOptions.DurableEntryWrites && IsDurableWrite(label))
        {
            var transaction = Scope.Current
                ?? throw new InvalidOperationException($"The entry's '{label}' write is made inside a domain transaction.");
            _ = transaction.Enlist(new object(), () => new EntryWrite(EntryCommits, label));
        }
        if (entryOptions.FailAt == label) throw new InjectedEntryFailure(label);
    }

    /// <summary>One entry write, recorded as its transaction decides it.</summary>
    private sealed class EntryWrite(EntryWriteOutcomes outcomes, string label) : ITransactionParticipant
    {
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            outcomes.Committed.Add(label);
            return ValueTask.CompletedTask;
        }

        public ValueTask RollbackAsync(CancellationToken cancellationToken)
        {
            outcomes.RolledBack.Add(label);
            return ValueTask.CompletedTask;
        }
    }

    // ---- sessions a selection left half entered -------------------------------------------------------------------

    /// <summary>
    /// Selects <see cref="SelectedCharacter"/> for <see cref="SelectingAccount"/> on <paramref name="connection"/> and
    /// takes it as far as <paramref name="stage"/>, with the production session entry and nothing after it: what a
    /// selection that stopped there leaves behind. Runs inside a job.
    /// </summary>
    /// <remarks>
    /// The containers are bound as the inventory lease binds them, before publication; publication is the production
    /// <c>SelectCharacterSessionEntryService.Publish</c> over this world's town areas, runtime and creatures, and duel
    /// readiness its <c>MarkPvpReady</c> over this world's lobby.
    /// </remarks>
    public SelectedSessionIdentity HalfEnter(NetworkConnectionContext connection, HalfEntry stage)
    {
        Assert.True(State.TryGetByConnection(connection.ConnectionId, out var user));
        var session = SelectedSessionIdentity.Create(SelectingAccount, SelectedCharacter, connection.ConnectionId,
            user!.Generation, ListenerPort);
        Assert.Null(Sessions.Select(session));
        Containers.Clear(SelectedCharacter);
        Containers.Register(SelectedCharacter, new EmptyBag());
        if (stage == HalfEntry.Selected) return session;

        var options = stage == HalfEntry.PublishedReadyToDuel
            ? new SessionEntryOptions { Channel = ChannelEntryKind.TotalMatchDuel }
            : SessionEntryOptions.Plain;
        var result = AtSpawn(Shape(Result, options));
        var entry = new Dfo.Server.Application.Sessions.SelectCharacterSessionEntryService(Sessions,
            new FixedCurrentViews(result), Locations, Lobby, RoomsWithoutLobbyList(), Runtime, Creatures);
        Sessions.EnterWorld(session);
        entry.Publish(session, result);
        if (stage == HalfEntry.PublishedReadyToDuel) entry.MarkPvpReady(session, result);
        return session;
    }

    /// <summary>The ruins: reward recovery finds nothing to recover; the selection offers one dungeon when asked to.</summary>
    private IDarkElfRuinsDomainService Ruins(bool offers) =>
        ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IDarkElfRuinsDomainService>(), (method, _) =>
        {
            switch (method.Name)
            {
                case nameof(IDarkElfRuinsDomainService.RecoverRewardsAsync):
                    RecordWrite("ruins-recover");
                    return (true, ValueTask.CompletedTask);
                case nameof(IDarkElfRuinsDomainService.SelectionAsync):
                    EntryLedger.Add("ruins-selection");
                    return (true, ValueTask.FromResult(new DarkElfRuinsSelection(1, 2, 1, 0, offers ? [1] : [])));
                default:
                    return (false, null);
            }
        });

    /// <summary>Every connection resolves to a channel of <paramref name="kind"/> on its own listener port.</summary>
    private sealed class EntryChannel(ChannelEntryKind kind) : Dfo.Server.Abstractions.Channel.IChannelEntryDomainService
    {
        private readonly Support.StubChannelEntryPolicy admitting = new();

        public ValueTask<ChannelLoginEntry> ResolveLoginAsync(int listenerPort, CancellationToken ct) =>
            admitting.ResolveLoginAsync(listenerPort, ct);

        public ValueTask<ChannelEntryIdentity> ResolveAsync(int listenerPort, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Support.StubChannelEntryPolicy.GeneralChannel with { ListenerPort = listenerPort, Kind = kind });

        public ValueTask<ChannelAdmissionRefusal?> RefuseAsync(ChannelEntryIdentity channel, AccountId accountId,
            CharacterId characterId, int characterLevel, CancellationToken cancellationToken) =>
            admitting.RefuseAsync(channel, accountId, characterId, characterLevel, cancellationToken);
    }

    /// <summary>The quest synchronization, which changes one accepted quest when told to.</summary>
    private sealed class RecordingQuests(Action<string> record, bool changes) : ISelectCharacterQuestEntryDomainService
    {
        public ValueTask<SelectCharacterQuestSynchronization?> SynchronizeAsync(SelectedSessionIdentity session,
            SelectCharacterResult result, CancellationToken cancellationToken)
        {
            record("quest");
            if (!changes) return ValueTask.FromResult<SelectCharacterQuestSynchronization?>(null);
            var updated = result with
            {
                CharacterEntry = result.CharacterEntry with
                {
                    Quests = result.CharacterEntry.Quests with { ActiveQuests = [new CharacterQuestProgressState(0, 77, 3)] },
                },
            };
            return ValueTask.FromResult<SelectCharacterQuestSynchronization?>(new(updated,
                new AcceptedQuestSynchronizationState([new AcceptedQuestProgressState(77, 3)])));
        }
    }

    /// <summary>The pet entry, which revives pet 88 when told to.</summary>
    private sealed class RecordingPets(List<string> ledger, bool revives) : ISelectCharacterPetEntryDomainService
    {
        public ValueTask<SelectCharacterPetRevival?> ReviveAsync(SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken)
        {
            ledger.Add("pet");
            if (!revives) return ValueTask.FromResult<SelectCharacterPetRevival?>(null);
            var updated = result with
            {
                CharacterEntry = result.CharacterEntry with
                {
                    Features = result.CharacterEntry.Features with
                    {
                        Pets = [new CharacterPetRuntimeState(88, 1, 0, 0, 0, 0, 0, [], 0)],
                    },
                },
            };
            return ValueTask.FromResult<SelectCharacterPetRevival?>(new(updated, new PetRevivalState(session.WireUserId, 88, 1)));
        }
    }
}

/// <summary>Which of the entry's durable writes committed and which rolled back, by ledger label.</summary>
internal sealed class EntryWriteOutcomes
{
    public List<string> Committed { get; } = [];
    public List<string> RolledBack { get; } = [];
}
