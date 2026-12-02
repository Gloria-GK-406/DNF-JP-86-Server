using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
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
}

internal sealed partial class SessionDepartureHarness
{
    /// <summary>The guild every guild member in these worlds belongs to.</summary>
    public static readonly GuildId EntryGuild = new(5);

    /// <summary>What the selection's domain stand-ins were asked to do, in call order.</summary>
    public List<string> EntryLedger { get; } = [];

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
            EntryLedger.Add(label);
            return (true, result);
        });

    /// <summary>The ruins: reward recovery finds nothing to recover; the selection offers one dungeon when asked to.</summary>
    private IDarkElfRuinsDomainService Ruins(bool offers) =>
        ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IDarkElfRuinsDomainService>(), (method, _) =>
        {
            switch (method.Name)
            {
                case nameof(IDarkElfRuinsDomainService.RecoverRewardsAsync):
                    EntryLedger.Add("ruins-recover");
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
    private sealed class RecordingQuests(List<string> ledger, bool changes) : ISelectCharacterQuestEntryDomainService
    {
        public ValueTask<SelectCharacterQuestSynchronization?> SynchronizeAsync(SelectedSessionIdentity session,
            SelectCharacterResult result, CancellationToken cancellationToken)
        {
            ledger.Add("quest");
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
