using System.Reflection;
using System.Reflection.Emit;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Tests.Sessions.Entry;

/// <summary>
/// RQ-003 / RQ-005 structure (AC-003, AC-005): entry participants and their next steps are given no boundary, the
/// slot order is defined once and is consistent, and the coordinator depends on no feature.
/// </summary>
/// <remarks>
/// The boundary list and the reachability rule are the session departure's
/// (<see cref="SessionDepartureStructureTests"/>), plus the fence through which the entry coordinator keeps its
/// participants from opening a transaction: a participant holding it could lift the fence it runs under.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionEntryStructureTests
{
    private static readonly Assembly[] Production = [typeof(ProtocolModule).Assembly, typeof(DomainTransactionScope).Assembly];

    /// <remarks>
    /// <see cref="The_sweep_finds_the_tests_own_participants_and_steps"/> keeps the query honest: an empty sweep cannot
    /// pass for a clean one.
    /// </remarks>
    [Fact]
    public void Participants_and_their_steps_hold_no_transaction_work_unit_outbox_or_fence()
    {
        var violations = Production.SelectMany(EntryTypes).SelectMany(Violations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Every step of the selection after its fixed ones is a production participant the sweep above reads, each
    /// registered by its own slice through the protocol module, in the slot its work belongs to.
    /// </summary>
    [Fact]
    public void The_sweep_finds_every_production_participant_and_the_protocol_module_registers_each()
    {
        var expected = new Dictionary<string, SessionEntrySlot>
        {
            ["Dfo.Server.Protocol.Game.PvpTotalMatchTeam.RepresentativeSwitchEntryParticipant"] = SessionEntrySlots.RosterRefreshVeto,
            ["Dfo.Server.Protocol.Game.StateSynchronization.ExpiredItemsEntryParticipant"] = SessionEntrySlots.ExpiredItems,
            ["Dfo.Server.Protocol.Game.Mailbox.ContractPuppetsEntryParticipant"] = SessionEntrySlots.ContractPuppets,
            ["Dfo.Server.Protocol.Game.MarriageHousing.HousingEntryParticipant"] = SessionEntrySlots.Housing,
            ["Dfo.Server.Protocol.Game.Dungeons.DungeonEffectRecoveryEntryParticipant"] = SessionEntrySlots.DungeonEffectRecovery,
            ["Dfo.Server.Protocol.Game.EquipmentLocks.EquipmentLockEntryParticipant"] = SessionEntrySlots.EquipmentLockCompletion,
            ["Dfo.Server.Protocol.Game.Achievements.AchievementEntryParticipant"] = SessionEntrySlots.AchievementPreparation,
            ["Dfo.Server.Protocol.Game.SeriaCommission.SeriaCommissionEntryParticipant"] = SessionEntrySlots.SeriaCommission,
            ["Dfo.Server.Protocol.Game.TitleBook.TitleBookEntryParticipant"] = SessionEntrySlots.TitlePreparation,
            ["Dfo.Server.Protocol.Game.StateSynchronization.DailyChallengeEntryParticipant"] = SessionEntrySlots.DailyChallengePreparation,
            ["Dfo.Server.Protocol.Game.LuckyPick.LuckyPickLoginParticipant"] = SessionEntrySlots.LuckyPickLogin,
            ["Dfo.Server.Protocol.Game.GrowthEquipment.GrowthEquipmentLoginParticipant"] = SessionEntrySlots.GrowthEquipmentLogin,
            ["Dfo.Server.Protocol.Game.PairPuzzle.PairPuzzleLoginParticipant"] = SessionEntrySlots.PairPuzzleLogin,
            ["Dfo.Server.Protocol.Game.LearnSkill.ExpertSkillEntryParticipant"] = SessionEntrySlots.ExpertSkillReconciliation,
            ["Dfo.Server.Protocol.Game.LearnSkill.SkillGroupEntryParticipant"] = SessionEntrySlots.SkillGroupInitialization,
            ["Dfo.Server.Protocol.Game.TownProjection.SpawnPlacementEntryParticipant"] = SessionEntrySlots.SpawnPlacement,
            ["Dfo.Server.Protocol.Game.EntryInventory.ContainerLeaseEntryParticipant"] = SessionEntrySlots.ContainerLease,
            ["Dfo.Server.Protocol.Game.GuildMemberInfo.GuildMemberInfoEntryParticipant"] = SessionEntrySlots.BatchAfterUserState,
            ["Dfo.Server.Protocol.Game.CareerChange.CareerChangeEntryParticipant"] = SessionEntrySlots.BatchAfterGuildMember,
            ["Dfo.Server.Protocol.Game.PvpBattle.PvpRecordEntryParticipant"] = SessionEntrySlots.BatchAfterHotkeys,
            ["Dfo.Server.Protocol.Game.NpcFavor.NpcFavorEntryParticipant"] = SessionEntrySlots.BatchAfterTownReady,
            ["Dfo.Server.Protocol.Game.UnitedFriend.FriendListEntryParticipant"] = SessionEntrySlots.BatchRelations,
            ["Dfo.Server.Protocol.Game.CharacterBuffs.GuildAttributeBuffEntryParticipant"] = SessionEntrySlots.BatchTail,
            ["Dfo.Server.Protocol.Game.EntryInventory.DailyRefillEntryParticipant"] = SessionEntrySlots.DailyRefill,
            ["Dfo.Server.Protocol.Game.DarkElfRuins.DarkElfRuinsEntryParticipant"] = SessionEntrySlots.Ruins,
            ["Dfo.Server.Protocol.Game.OnlineTicketRefill.OnlineTicketRefillEntryParticipant"] = SessionEntrySlots.TicketRefill,
            ["Dfo.Server.Protocol.Game.SeriaDecoration.SeriaDecorationLoginParticipant"] = SessionEntrySlots.SeriaDecorationLogin,
            ["Dfo.Server.Protocol.Game.AdventurerTraining.TrainingLoginParticipant"] = SessionEntrySlots.AdventurerTrainingLogin,
            ["Dfo.Server.Protocol.Game.Fishing.FishingLoginParticipant"] = SessionEntrySlots.FishingLogin,
            ["Dfo.Server.Protocol.Game.PhoenixWeapon.PhoenixStarterEntryParticipant"] = SessionEntrySlots.PhoenixStarterMail,
            ["Dfo.Server.Protocol.Game.SaveHotkeys.HotkeyProfileEntryParticipant"] = SessionEntrySlots.Hotkeys,
            ["Dfo.Server.Protocol.Game.TownProjection.TownPresenceEntryParticipant"] = SessionEntrySlots.Town,
            ["Dfo.Server.Protocol.Game.HotDeal.HotDealEntryParticipant"] = SessionEntrySlots.HotDealAnnouncement,
            ["Dfo.Server.Protocol.Game.AntonRaid.AntonRaidArrivalEntryParticipant"] = SessionEntrySlots.AntonArrival,
            ["Dfo.Server.Protocol.Game.UnitedFriend.RelationPresenceEntryParticipant"] = SessionEntrySlots.RelationPresence,
            ["Dfo.Server.Protocol.Game.GuildPresence.GuildPresenceEntryParticipant"] = SessionEntrySlots.GuildPresence,
            ["Dfo.Server.Protocol.Game.PvpChannelInfo.PvpLobbyEntryParticipant"] = SessionEntrySlots.PvpLobby,
            ["Dfo.Server.Protocol.Game.QuestProgress.QuestSynchronizationEntryParticipant"] = SessionEntrySlots.Quests,
            ["Dfo.Server.Protocol.Game.Creatures.PetRevivalEntryParticipant"] = SessionEntrySlots.Pet,
            ["Dfo.Server.Protocol.Game.Weakness.WeaknessEntryParticipant"] = SessionEntrySlots.Weakness,
            ["Dfo.Server.Protocol.Game.StateSynchronization.ItemUsageEntryParticipant"] = SessionEntrySlots.ItemUsage,
            ["Dfo.Server.Protocol.Game.StateSynchronization.UsageQuotaEntryParticipant"] = SessionEntrySlots.UsageQuotas,
            ["Dfo.Server.Protocol.Game.SaoTowerEntryParticipant"] = SessionEntrySlots.Sao,
            ["Dfo.Server.Protocol.Game.StateSynchronization.LotteryCounterEntryParticipant"] = SessionEntrySlots.LotteryExperiment,
            ["Dfo.Server.Protocol.Game.GuildAttendance.GuildAttendanceEntryParticipant"] = SessionEntrySlots.GuildAttendance,
            ["Dfo.Server.Protocol.Game.GuildAttendance.GuildContributionEntryParticipant"] = SessionEntrySlots.GuildContribution,
            ["Dfo.Server.Protocol.Game.GuildDungeon.GuildDungeonEntryParticipant"] = SessionEntrySlots.GuildDungeon,
            ["Dfo.Server.Protocol.Game.GuildVolunteers.GuildVolunteerEntryParticipant"] = SessionEntrySlots.GuildVolunteer,
        };
        var swept = Production.SelectMany(EntryTypes).Where(typeof(ISessionEntryParticipant).IsAssignableFrom).ToArray();
        foreach (var (name, slot) in expected)
        {
            var type = Assert.Single(swept, type => type.FullName == name);
            var participant = (ISessionEntryParticipant)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            Assert.Same(slot, participant.Slot);
        }

        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var registered = services.Where(descriptor => descriptor.ServiceType == typeof(ISessionEntryParticipant))
            .Select(descriptor => descriptor.ImplementationType!.FullName!).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(swept.Select(type => type.FullName!).Order(StringComparer.Ordinal), registered);
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), registered);
    }

    [Fact]
    public void The_sweep_finds_the_tests_own_participants_and_steps()
    {
        var found = EntryTypes(typeof(SessionEntryStructureTests).Assembly).ToArray();

        Assert.Contains(typeof(Compliant), found);
        Assert.Contains(typeof(CompliantBody), found);
        Assert.Contains(typeof(Dfo.Server.Protocol.Game.SelectCharacter.SelectedCharacterEntryBody),
            Production.SelectMany(EntryTypes));
        Assert.Contains(typeof(SessionEntryCoordinatorTests.Participant), found);
        Assert.Contains(typeof(SessionEntryCoordinatorTests.Step), found);
        Assert.Empty(Violations(typeof(Compliant)));
        Assert.Empty(Violations(typeof(CompliantBody)));
    }

    [Theory]
    [InlineData(typeof(TakesWorkUnits))]
    [InlineData(typeof(HoldsTheScope))]
    [InlineData(typeof(TakesTheAccessor))]
    [InlineData(typeof(TakesOutboxes))]
    [InlineData(typeof(TakesMessageOutbox))]
    [InlineData(typeof(TakesProjections))]
    [InlineData(typeof(TakesOrdering))]
    [InlineData(typeof(TakesLazyOutboxes))]
    [InlineData(typeof(TakesTheFence))]
    [InlineData(typeof(InheritsTheScope))]
    [InlineData(typeof(StepTakesWorkUnits))]
    [InlineData(typeof(BodyTakesTheOutbox))]
    public void A_participant_or_step_given_a_boundary_is_refused(Type counterexample)
    {
        Assert.Contains(counterexample, EntryTypes(typeof(SessionEntryStructureTests).Assembly));
        Assert.NotEmpty(Violations(counterexample));
    }

    /// <summary>
    /// The slot order lives only in <see cref="SessionEntrySlots"/>: no other type holds a slot statically, and no
    /// other code creates one.
    /// </summary>
    [Fact]
    public void The_slot_order_is_defined_in_one_place()
    {
        var violations = Production.SelectMany(Loadable).SelectMany(TableViolations).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
        // The creation sweep must see the table itself create the slots, or a reader that found nothing would pass.
        Assert.Contains(typeof(SessionEntrySlots), Production.SelectMany(Loadable).Where(CreatesSlots));
    }

    [Fact]
    public void A_second_table_is_refused()
    {
        Assert.Equal(
            [$"{nameof(SecondTable)}.{nameof(SecondTable.Slot)} holds an entry slot outside {nameof(SessionEntrySlots)}",
                $"{nameof(SecondTable)}.{nameof(SecondTable.Ordered)} holds an entry slot outside {nameof(SessionEntrySlots)}",
                $"{nameof(SecondTable)} creates an entry slot outside {nameof(SessionEntrySlots)}"],
            TableViolations(typeof(SecondTable)));
        Assert.Equal([$"{nameof(SlotMaker)} creates an entry slot outside {nameof(SessionEntrySlots)}"], TableViolations(typeof(SlotMaker)));
    }

    [Fact]
    public void The_slot_table_is_consistent_and_ordered_by_stage()
    {
        Assert.Empty(SessionEntrySlots.Inconsistencies(SessionEntrySlots.Ordered));
        // A steps slot tolerates failures and protects a session through the transactions of its steps.
        Assert.Empty(SessionEntrySlots.Inconsistencies(
            [new("Steps", SessionEntryStage.PostPublication, SessionEntryBoundary.Steps, SessionEntryProtection.Recipient, tolerant: true)]));
        Assert.Equal(SessionEntrySlots.Ordered.OrderBy(slot => slot.Stage), SessionEntrySlots.Ordered);
        // Every static slot of the table is listed in its order, so none is known yet never run.
        var declared = typeof(SessionEntrySlots).GetProperties(BindingFlags.Static | BindingFlags.Public)
            .Where(property => property.PropertyType == typeof(SessionEntrySlot))
            .Select(property => (SessionEntrySlot)property.GetValue(null)!);
        Assert.Equal(declared.OrderBy(SessionEntrySlots.OrderOf), SessionEntrySlots.Ordered);
    }

    [Fact]
    public void Only_town_and_duel_lobby_have_their_respective_shared_projection_channels()
    {
        Assert.Equal(
            [(SessionEntrySlots.Town, SessionEntryProjectionAccess.Projections),
                (SessionEntrySlots.PvpLobby, SessionEntryProjectionAccess.Outbox)],
            SessionEntrySlots.Ordered.Where(slot => slot.ProjectionAccess != SessionEntryProjectionAccess.None)
                .Select(slot => (slot, slot.ProjectionAccess)));
    }

    [Theory]
    [InlineData("EarlyProjection gives shared projection access outside a post-publication participant without a transaction")]
    [InlineData("WriteProjection gives shared projection access outside a post-publication participant without a transaction")]
    [InlineData("Late (BeforeSnapshot) comes after Published (PostPublication)")]
    [InlineData("Early has a transaction of its own before publication")]
    [InlineData("EarlySteps has a transaction of its own before publication")]
    [InlineData("Lenient tolerates failures without a transaction of its own")]
    [InlineData("Guarded protects a session without a transaction of its own")]
    [InlineData("Body places the entry body with a boundary, a tolerance or before the snapshot")]
    [InlineData("Twice is listed twice")]
    public void An_inconsistent_table_is_named(string expected)
    {
        Assert.Contains(expected, SessionEntrySlots.Inconsistencies(InconsistentTables[expected]));
    }

    private static readonly Dictionary<string, SessionEntrySlot[]> InconsistentTables = new()
    {
        ["EarlyProjection gives shared projection access outside a post-publication participant without a transaction"] =
            [new("EarlyProjection", SessionEntryStage.AfterSnapshot, projectionAccess: SessionEntryProjectionAccess.Projections)],
        ["WriteProjection gives shared projection access outside a post-publication participant without a transaction"] =
            [new("WriteProjection", SessionEntryStage.PostPublication, SessionEntryBoundary.Write,
                projectionAccess: SessionEntryProjectionAccess.Outbox)],
        ["Late (BeforeSnapshot) comes after Published (PostPublication)"] =
            [new("Published", SessionEntryStage.PostPublication), new("Late", SessionEntryStage.BeforeSnapshot)],
        ["Early has a transaction of its own before publication"] =
            [new("Early", SessionEntryStage.AfterSnapshot, SessionEntryBoundary.Write)],
        ["EarlySteps has a transaction of its own before publication"] =
            [new("EarlySteps", SessionEntryStage.BeforeSnapshot, SessionEntryBoundary.Steps)],
        ["Lenient tolerates failures without a transaction of its own"] =
            [new("Lenient", SessionEntryStage.PostPublication, tolerant: true)],
        ["Guarded protects a session without a transaction of its own"] =
            [new("Guarded", SessionEntryStage.PostPublication, protection: SessionEntryProtection.Session)],
        ["Body places the entry body with a boundary, a tolerance or before the snapshot"] =
            [new("Body", SessionEntryStage.PostPublication, SessionEntryBoundary.Write, tolerant: true, owner: SessionEntrySlotOwner.EntryBody)],
        ["Twice is listed twice"] =
            [new("Twice", SessionEntryStage.PostPublication), new("Twice", SessionEntryStage.PostPublication)],
    };

    /// <summary>
    /// The coordinator knows no feature: a new entry step changes registrations and, at most, the slot table, never
    /// its constructor. This is its whole mechanism: the participants; the stage mechanism (work units, the participant
    /// fence, the outbox, the projections, the log); and what the fixed steps use themselves: authentication and the
    /// connection's generation, the session directory, the channel, the previous session's departure, the closes, the
    /// preflight and snapshot read, publication, the entry body and the trailing-frame switch.
    /// </summary>
    /// <remarks>
    /// The list pins the mechanism exactly; <see cref="The_coordinator_takes_no_feature_type"/> says why none of it is a
    /// feature's, so a change to the list is checked for more than its length.
    /// </remarks>
    [Fact]
    public void The_coordinator_depends_on_no_feature()
    {
        Assert.Equal(
            [typeof(IEnumerable<ISessionEntryParticipant>), typeof(ICommandWorkUnits), typeof(IParticipantTransactionFence),
                typeof(IOnlineUserQueryDomainService), typeof(ISelectedSessionDomainService), typeof(IGameCommandOutbox),
                typeof(ICommandProjections), typeof(Dfo.Server.Abstractions.Channel.IChannelEntryDomainService),
                typeof(ICommandSessionDeparture), typeof(Dfo.Server.Abstractions.Networking.ICommandConnectionClosures),
                typeof(Dfo.Server.Abstractions.Characters.ISelectCharacterPreparationDomainService),
                typeof(ISelectCharacterSessionEntryDomainService), typeof(ISessionEntryBody),
                typeof(Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterDeliveryOptions),
                typeof(ILogger<SessionEntryCoordinator>)],
            Assert.Single(typeof(SessionEntryCoordinator).GetConstructors()).GetParameters().Select(parameter => parameter.ParameterType));
    }

    /// <summary>
    /// No constructor parameter of the coordinator belongs to a feature: outside the selection slice and the command
    /// and transaction mechanism, the coordinator takes only what a named table lists with its reason
    /// (<see cref="FeatureTypes"/>).
    /// </summary>
    [Fact]
    public void The_coordinator_takes_no_feature_type()
    {
        var parameters = Assert.Single(typeof(SessionEntryCoordinator).GetConstructors()).GetParameters()
            .Select(parameter => parameter.ParameterType).ToArray();
        var violations = FeatureTypes(parameters).ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
        // The tables are closed both ways: each entry is a parameter today, a shared entry is one a participant takes
        // too, and a fixed step's own seam is one no participant takes.
        var participantTypes = ParticipantDependencies();
        Assert.All(SharedWithParticipants.Keys.Concat(FixedStepSeams.Keys), type => Assert.Contains(type, parameters));
        Assert.All(SharedWithParticipants.Keys, type => Assert.Contains(type, participantTypes));
        Assert.All(FixedStepSeams.Keys, type => Assert.DoesNotContain(type, participantTypes));
        Assert.Empty(SharedWithParticipants.Keys.Intersect(FixedStepSeams.Keys));
    }

    /// <summary>Each way a feature could reach the coordinator's constructor is named.</summary>
    [Theory]
    // Only the achievement participant takes it: the feature's own service.
    [InlineData(typeof(Dfo.Server.Abstractions.Achievements.IAchievementDomainService))]
    // A feature's service no participant takes: refused because no table lists it.
    [InlineData(typeof(Dfo.Server.Abstractions.Auction.IAuctionHouseDomainService))]
    // A registration collection, which is what the selection command took before the ticket refills were a participant.
    [InlineData(typeof(IEnumerable<Dfo.Server.Abstractions.Inventory.OnlineTicketRefillRegistration>))]
    [InlineData(typeof(Dfo.Server.Abstractions.Inventory.OnlineTicketRefillRegistration))]
    // Another protocol slice's projection and switch, and a feature type in the game protocol's root namespace.
    [InlineData(typeof(Dfo.Server.Protocol.Game.PvpTotalMatchTeam.PvpTotalMatchCandidateProjection))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.StateSynchronization.LotteryCounterExperimentOptions))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.DespairClearRewardEncoder))]
    // A participant itself rather than through the registered set.
    [InlineData(typeof(Dfo.Server.Protocol.Game.SelectCharacter.SelectedCharacterEntryBody))]
    // An application service that is no command mechanism.
    [InlineData(typeof(Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureCoordinator))]
    public void A_feature_type_given_to_the_coordinator_is_named(Type feature) =>
        Assert.NotEmpty(FeatureTypes([feature]));

    [Fact]
    public void Only_a_write_slot_names_a_unit()
    {
        Assert.Throws<ArgumentException>(() =>
            new SessionEntrySlot("Named", SessionEntryStage.PostPublication, SessionEntryBoundary.Steps, unitName: "Unit"));
        Assert.Null(SessionEntrySlots.TicketRefill.UnitName);
        Assert.Equal("ReviveSelectedCharacterPet", SessionEntrySlots.Pet.UnitName);
    }

    private const string SelectionSlice = "Dfo.Server.Protocol.Game.SelectCharacter";

    /// <summary>
    /// What the coordinator's fixed steps and some participants both take, each for its own use: the overlap that
    /// does not make the type a feature's.
    /// </summary>
    private static readonly IReadOnlyDictionary<Type, string> SharedWithParticipants = new Dictionary<Type, string>
    {
        [typeof(ISelectedSessionDomainService)] =
            "the session directory: the fixed steps select, publish and check the session current; participants read it",
        [typeof(IOnlineUserQueryDomainService)] =
            "authentication and the connection's generation are fixed steps; the hotkey participant reads the online user",
        [typeof(Dfo.Server.Abstractions.Channel.IChannelEntryDomainService)] =
            "the channel is resolved and admitted in the fixed steps; the friend list reads other channels through it",
        [typeof(ISelectCharacterSessionEntryDomainService)] =
            "publication is a fixed step; the duel lobby participant plans the duel publication and marks the session ready",
    };

    /// <summary>
    /// The seams only the coordinator's own fixed steps and stage mechanism use, outside the selection slice and the
    /// command and transaction mechanism namespaces.
    /// </summary>
    private static readonly IReadOnlyDictionary<Type, string> FixedStepSeams = new Dictionary<Type, string>
    {
        [typeof(IGameCommandOutbox)] =
            "the stage mechanism registers participants' frames and the refusal frames on it; a participant gets a guarded view",
        [typeof(ICommandProjections)] =
            "the stage mechanism projects participants' notices on it; a participant gets a guarded view",
        [typeof(Dfo.Server.Abstractions.Networking.ICommandConnectionClosures)] =
            "the closes: the displaced connection and, once the entry failed past selection, this one",
        [typeof(Dfo.Server.Abstractions.Characters.ISelectCharacterPreparationDomainService)] =
            "the read-only preflight and snapshot read",
    };

    /// <summary>
    /// Why each of <paramref name="parameters"/> would be a feature's. The selection slice
    /// (<c>Dfo.Server.Protocol.Game.SelectCharacter</c> and below) and the application's command and transaction
    /// mechanism are the coordinator's own; any other type passes only when <see cref="SharedWithParticipants"/> or
    /// <see cref="FixedStepSeams"/> names it. Refused as well: a registered collection of anything but the participants,
    /// a participant, step or body itself, and a dependency a production participant takes that is not listed as
    /// shared.
    /// </summary>
    private static IEnumerable<string> FeatureTypes(IEnumerable<Type> parameters)
    {
        var participantTypes = ParticipantDependencies();
        foreach (var parameter in parameters)
        {
            var type = parameter;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                type = type.GetGenericArguments()[0];
                if (type != typeof(ISessionEntryParticipant))
                    yield return $"{Format(parameter)} is a registered collection, not the participants";
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ILogger<>)) continue;
            var named = SharedWithParticipants.ContainsKey(type) || FixedStepSeams.ContainsKey(type);
            var own = type.Assembly == typeof(ProtocolModule).Assembly
                ? type.Namespace == SelectionSlice || type.Namespace?.StartsWith(SelectionSlice + ".", StringComparison.Ordinal) == true
                : type.Assembly == typeof(DomainTransactionScope).Assembly
                    && (type.Namespace == typeof(ICommandWorkUnits).Namespace || type.Namespace == typeof(DomainTransactionScope).Namespace);
            if (!own && !named)
                yield return $"{Format(parameter)} ({type.Namespace}) is neither the selection's own nor a named seam";
            if (EntryTypes(type.Assembly).Contains(type))
                yield return $"{Format(parameter)} is an entry participant, step or body itself";
            if (participantTypes.Contains(type) && !SharedWithParticipants.ContainsKey(type))
                yield return $"{Format(parameter)} is what a production entry participant takes for its feature";
        }
    }

    /// <summary>Every constructor parameter type of the production participants and their steps, collections unwrapped.</summary>
    private static IReadOnlySet<Type> ParticipantDependencies() =>
        Production.SelectMany(EntryTypes)
            .Where(type => !typeof(ISessionEntryBody).IsAssignableFrom(type))
            .SelectMany(type => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType is { IsGenericType: true } generic
                && generic.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? generic.GetGenericArguments()[0] : parameter.ParameterType)
            .ToHashSet();

    private static string Format(Type type) =>
        type.IsGenericType ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Format))}>" : type.Name;

    /// <remarks>
    /// The entry body is held to the same rules: it hands its frames to the coordinator like a participant, and one
    /// holding an outbox could register them outside the stage's transaction.
    /// </remarks>
    private static IEnumerable<Type> EntryTypes(Assembly assembly) =>
        Loadable(assembly).Where(type => type is { IsClass: true, IsAbstract: false }
            && (typeof(ISessionEntryParticipant).IsAssignableFrom(type) || typeof(ISessionEntryStep).IsAssignableFrom(type)
                || typeof(ISessionEntryBody).IsAssignableFrom(type)));

    internal static IReadOnlyList<string> Violations(Type type) =>
        [.. SessionDepartureStructureTests.Violations(type), .. FenceViolations(type)];

    /// <summary>The fence, held as a constructor parameter or a field up the class chain, as the departure rule reads.</summary>
    private static IEnumerable<string> FenceViolations(Type type)
    {
        foreach (var constructor in type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            foreach (var parameter in constructor.GetParameters())
                if (Carries(parameter.ParameterType, typeof(IParticipantTransactionFence)))
                    yield return $"{type.Name}({parameter.ParameterType.Name} {parameter.Name}) reaches {nameof(IParticipantTransactionFence)}";
        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (Carries(field.FieldType, typeof(IParticipantTransactionFence)))
                    yield return $"{type.Name}.{field.Name} ({current.Name}) reaches {nameof(IParticipantTransactionFence)}";
    }

    private static IReadOnlyList<string> TableViolations(Type type)
    {
        for (var owner = type; owner is not null; owner = owner.DeclaringType)
            if (owner == typeof(SessionEntrySlots)) return [];
        var violations = new List<string>();
        const BindingFlags statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        // A closure class caches lambdas that merely read a slot; it holds none. What it creates still counts below.
        var generated = type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute));
        var members = generated ? [] : type.GetFields(statics).Where(field => !field.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Select(field => (field.Name, Type: field.FieldType))
            .Concat(type.GetProperties(statics).Select(property => (property.Name, Type: property.PropertyType)));
        foreach (var (name, memberType) in members)
            if (Carries(memberType, typeof(SessionEntrySlot)))
                violations.Add($"{type.Name}.{name} holds an entry slot outside {nameof(SessionEntrySlots)}");
        if (CreatesSlots(type))
            violations.Add($"{type.Name} creates an entry slot outside {nameof(SessionEntrySlots)}");
        return violations;
    }

    /// <summary>Whether any method or constructor of <paramref name="type"/> runs <c>newobj</c> on a slot constructor.</summary>
    /// <remarks>
    /// Reads the IL for the <c>newobj</c> opcode and resolves its operand. A byte that only looks like the opcode
    /// resolves to nothing or to another constructor, so it cannot be mistaken for a slot being made. Nested types,
    /// such as compiler-generated closures, are read as part of the type that declares them.
    /// </remarks>
    private static bool CreatesSlots(Type type)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
        IEnumerable<MethodBase> bodies = [.. type.GetMethods(all), .. type.GetConstructors(all)];
        if (bodies.Any(Creates)) return true;
        return type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Any(CreatesSlots);

        static bool Creates(MethodBase method)
        {
            byte[]? il;
            try { il = method.GetMethodBody()?.GetILAsByteArray(); }
            catch (Exception error) when (error is InvalidOperationException or BadImageFormatException) { return false; }
            if (il is null) return false;
            for (var index = 0; index + 4 < il.Length; index++)
            {
                if (il[index] != OpCodes.Newobj.Value) continue;
                try
                {
                    var target = method.Module.ResolveMethod(BitConverter.ToInt32(il, index + 1),
                        method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null,
                        method.IsGenericMethod ? method.GetGenericArguments() : null);
                    if (target is ConstructorInfo && target.DeclaringType == typeof(SessionEntrySlot)) return true;
                }
                catch (Exception error) when (error is ArgumentException or BadImageFormatException or MissingMemberException
                    or TypeLoadException)
                {
                }
            }

            return false;
        }
    }

    private static bool Carries(Type type, Type item) =>
        item.IsAssignableFrom(type) || (type.HasElementType && Carries(type.GetElementType()!, item))
        || (type.IsGenericType && type.GetGenericArguments().Any(argument => Carries(argument, item)));

    private static IEnumerable<Type> Loadable(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException partial) { return partial.Types.OfType<Type>(); }
    }

    // ---- samples --------------------------------------------------------------------------------------------------

    private abstract class Sample : ISessionEntryParticipant
    {
        public SessionEntrySlot Slot => SessionEntrySlots.Hotkeys;

        public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    /// <summary>A participant reaching the world only through a domain service, as every participant should.</summary>
    private sealed class Compliant(ISelectedSessionDomainService sessions) : Sample
    {
        public override string ToString() => sessions.ToString()!;
    }

    private sealed class TakesWorkUnits(ICommandWorkUnits units) : Sample
    {
        public override string ToString() => units.ToString()!;
    }

    private sealed class HoldsTheScope : Sample
    {
        private readonly DomainTransactionScope? scope = null;

        public override string ToString() => scope?.ToString() ?? string.Empty;
    }

    private sealed class TakesTheAccessor(Dfo.Server.Abstractions.Transactions.IDomainTransactionAccessor accessor) : Sample
    {
        public override string ToString() => accessor.ToString()!;
    }

    private sealed class TakesOutboxes(IEnumerable<IGameCommandOutbox> outboxes) : Sample
    {
        public override string ToString() => outboxes.ToString()!;
    }

    private sealed class TakesMessageOutbox(Dfo.Server.Abstractions.Networking.ICommandMessageOutbox outbox) : Sample
    {
        public override string ToString() => outbox.ToString()!;
    }

    private sealed class TakesProjections(ICommandProjections projections) : Sample
    {
        public override string ToString() => projections.ToString()!;
    }

    private sealed class TakesOrdering(Dfo.Server.Abstractions.Execution.IOutboundOrdering ordering) : Sample
    {
        public override string ToString() => ordering.ToString()!;
    }

    private sealed class TakesLazyOutboxes(Lazy<Dfo.Server.Application.Execution.Outbox.GameplayOutboxes> outboxes) : Sample
    {
        public override string ToString() => outboxes.ToString()!;
    }

    private sealed class TakesTheFence(IParticipantTransactionFence fence) : Sample
    {
        public override string ToString() => fence.ToString()!;
    }

    private abstract class ScopedBase(DomainTransactionScope scope) : Sample
    {
        public override string ToString() => scope.ToString()!;
    }

    /// <summary>Holds the boundary in a base class and only passes it on itself.</summary>
    private sealed class InheritsTheScope(DomainTransactionScope scope) : ScopedBase(scope);

    private sealed class StepTakesWorkUnits(ICommandWorkUnits units) : ISessionEntryStep
    {
        public string UnitName => units.ToString()!;

        public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private abstract class BodySample : ISessionEntryBody
    {
        public ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    /// <summary>An entry body that only projects what it is handed, as the production one does.</summary>
    private sealed class CompliantBody : BodySample;

    private sealed class BodyTakesTheOutbox(IGameCommandOutbox outbox) : BodySample
    {
        public override string ToString() => outbox.ToString()!;
    }

    private static class SecondTable
    {
        public static SessionEntrySlot Slot { get; } = new("Stray", SessionEntryStage.PostPublication);

        public static IReadOnlyList<SessionEntrySlot> Ordered { get; } = [Slot];
    }

    /// <summary>Makes a slot without holding one statically, which the coordinator would refuse only at run time.</summary>
    private sealed class SlotMaker : Sample
    {
        public SessionEntrySlot Make() => new("Made", SessionEntryStage.PostPublication);
    }
}
