using Dfo.Server.Data.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.WeeklyAttendance;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ExpertJobs;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.StreetAssault;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
namespace Dfo.Server.Testing;

// Component tests supply the domain boundaries under observation. Unused collaborators fail
// explicitly, so an added production dependency cannot silently turn into a no-op in this fixture.
internal static class ProtocolAlgorithmFixture
{
    internal static SelectedCharacterEntryBody EntryBody(Action<IServiceCollection>? configure = null) =>
        new(ManagedEventClients(configure), TestRequired.Absent<ICraneMinigameDomainService>((_, _) => null));

    internal static ManagedEventClientProjection ManagedEventClients(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddManagedEventsSlice();
        services.AddSingleton<IParticipantTransactionFence>(TestRequired.TransactionScope());
        services.AddWeeklyAttendanceSlice();
        services.AddSingleton(TestRequired.Absent<IWeeklyAttendanceDomainService>((_, _) =>
            ValueTask.FromResult(WeeklyAttendanceState.Empty)));
        configure?.Invoke(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ManagedEventClientProjection>();
    }

    internal static T Create<T>(params object?[] supplied) where T : class
    {
        var values = Complete(supplied).ToList();
        var ctor = typeof(T).GetConstructors().Single();
        var arguments = ctor.GetParameters().Select(parameter =>
            (parameter.ParameterType == typeof(IDungeonDepartureTrigger)
                || parameter.ParameterType == typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator))
            && !values.Any(parameter.ParameterType.IsInstanceOfType)
                ? null
                : Argument(parameter, values)).ToArray();
        // An unsupplied departure trigger is the real coordinator over the real finishing participants,
        // built over the same delivery registry, card control, sessions and outbox the component itself
        // was given, so a test observes the departure finishes exactly where it did before the trigger.
        for (var index = 0; index < arguments.Length; index++)
            if (arguments[index] is null && ctor.GetParameters()[index].ParameterType == typeof(IDungeonDepartureTrigger))
                arguments[index] = Departures([.. arguments.OfType<object>(), .. values]);
        // An unsupplied session entry coordinator is the real one over every production entry participant, each built
        // from the same collaborators the component itself was given, as the departure trigger above is.
        for (var index = 0; index < arguments.Length; index++)
            if (arguments[index] is null
                && ctor.GetParameters()[index].ParameterType == typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator))
                arguments[index] = Entries([.. arguments.OfType<object>(), .. values]);
        var created = (T)ctor.Invoke(arguments);
        suppliedTo.AddOrUpdate(created, values.ToArray());
        return created;
    }

    /// <summary>The real departure coordinator and participants over the first collaborators of each kind in <paramref name="values"/>.</summary>
    internal static IDungeonDepartureTrigger Departures(params object?[] values)
    {
        var present = values.OfType<object>().ToArray();
        var registry = present.OfType<Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry>().FirstOrDefault()
            ?? new Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry();
        var sessions = present.OfType<ISelectedSessionDomainService>().FirstOrDefault() ?? Default<ISelectedSessionDomainService>();
        var cards = present.OfType<IDungeonCardPresentationControl>().FirstOrDefault() ?? Default<IDungeonCardPresentationControl>();
        var outbox = present.OfType<IGameCommandOutbox>().FirstOrDefault() ?? Default<IGameCommandOutbox>();
        return new Dfo.Server.Protocol.Game.Dungeons.Departure.DungeonDepartureCoordinator(
            [
                new Dfo.Server.Protocol.Game.CharacterBuffs.DungeonBuffDepartureParticipant(registry, sessions),
                new Dfo.Server.Protocol.Game.CardReward.DungeonCardDepartureParticipant(cards),
                new Dfo.Server.Protocol.Game.Dungeons.DungeonDeliveryDepartureParticipant(registry),
            ],
            outbox, NullLogger<Dfo.Server.Protocol.Game.Dungeons.Departure.DungeonDepartureCoordinator>.Instance);
    }

    /// <summary>
    /// The real session entry coordinator over every production entry participant, each built by <see cref="Create{T}"/>
    /// over <paramref name="values"/>, and the coordinator's own mechanism over the first collaborators of each kind.
    /// </summary>
    internal static Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator Entries(params object?[] values)
    {
        var present = values.OfType<object>().ToArray();
        var create = typeof(ProtocolAlgorithmFixture).GetMethod(nameof(Create), BindingFlags.Static | BindingFlags.NonPublic)!;
        var participants = EntryParticipantTypes
            .Select(type =>
            {
                try { return (Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryParticipant)create.MakeGenericMethod(type).Invoke(null, [present])!; }
                catch (TargetInvocationException error) when (error.InnerException is not null)
                { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
            })
            .ToArray();
        return Create<Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator>([.. present, participants]);
    }

    /// <summary>Every production session entry participant, as the protocol slices register them.</summary>
    internal static IReadOnlyList<Type> EntryParticipantTypes { get; } =
        typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryParticipant).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false }
                && typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryParticipant).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

    private static object? Argument(ParameterInfo parameter, List<object> values) =>
        values.LastOrDefault(parameter.ParameterType.IsInstanceOfType) ?? (parameter.HasDefaultValue ? parameter.DefaultValue
            : parameter.ParameterType == typeof(IDungeonParticipationDomainService) ? Participation(values)
            : parameter.ParameterType == typeof(Dfo.Server.Abstractions.Activities.IPartyAdmissionDomainService) ? PartyAdmission([.. values])
            : parameter.ParameterType == typeof(ITownTransitDomainService) ? Transit(values)
            : parameter.ParameterType == typeof(IExpertStoreDomainService) ? Stores(values)
            : parameter.ParameterType == typeof(IDungeonExitDomainService) ? Exit(values.ToArray())
            : parameter.ParameterType == typeof(IEntryPlacementRuleService) ? Placement(values)
            : parameter.ParameterType == typeof(ILuckyCharacterPlayerDomainService)
                ? TestRequired.Absent<ILuckyCharacterPlayerDomainService>((method, _) =>
                    method.Name == "ReadRosterAsync" ? ValueTask.FromResult(LuckyCharacterPeriod.Closed) : null)
            : parameter.ParameterType == typeof(ISeriaCommissionDomainService)
                ? TestRequired.Absent<ISeriaCommissionDomainService>((method, _) =>
                    method.Name == nameof(ISeriaCommissionDomainService.NeedsEntryAsync) ? ValueTask.FromResult(false) : null)
            : Default(parameter.ParameterType));

    /// <summary>
    /// The real party admission over the sessions and the activity store among <paramref name="values"/>, the last of
    /// each kind.
    /// </summary>
    /// <remarks>
    /// The admission reads the store alone: the one supplied, else the one a run service built by hand writes, else a
    /// fresh one nobody writes. A test whose party command must meet an occupancy writes that store where it arranges it.
    /// </remarks>
    internal static Dfo.Server.Abstractions.Activities.IPartyAdmissionDomainService PartyAdmission(params object?[] values)
    {
        var present = values.OfType<object>().ToList();
        var sessions = present.OfType<ISelectedSessionDomainService>().LastOrDefault() ?? Default<ISelectedSessionDomainService>();
        var activities = present.OfType<Dfo.Server.Application.Activities.CharacterActivityStore>().LastOrDefault()
            ?? DungeonRunTestComposition.ActivitiesOf(present.OfType<IDungeonRunQueryDomainService>().LastOrDefault())
            ?? new Dfo.Server.Application.Activities.CharacterActivityStore(TestRequired.TransactionScope(), sessions);
        return new Dfo.Server.Application.Activities.PartyAdmissionDomainService(
            new Dfo.Server.Application.Activities.CharacterActivityAdmission(
                new Dfo.Server.Application.Activities.CharacterActivityReading(sessions, activities)));
    }

    // Departures go through the exit service; unless a test supplies one, it is built over the
    // party and run departure doubles the test supplied.
    internal static IDungeonExitDomainService Exit(params object?[] values) =>
        new Dfo.Server.Application.World.DungeonExitDomainService(
            values.OfType<Dfo.Server.Abstractions.Parties.IPartyService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Parties.IPartyService>(),
            values.OfType<IDungeonRunDepartureDomainService>().LastOrDefault() ?? Default<IDungeonRunDepartureDomainService>());
    // No dungeon these stand-ins enter is a SAO floor.
    public class NoSaoFloors : System.Reflection.DispatchProxy
    {
        internal static ISaoTowerRuleService Create() => Create<ISaoTowerRuleService, NoSaoFloors>();
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args) =>
            method!.Name == nameof(ISaoTowerRuleService.Supports) ? false : throw new NotSupportedException(method.Name);
    }
    // A stand-in intent store still answers with the real matching rule.
    internal static DungeonEntryIntent? AuthorizeIntent(Dfo.Server.Data.World.SelectedSessionIdentity session, DungeonEntryIntent? held, int dungeonId, bool mirror)
    {
        var real = new Dfo.Server.Application.World.DungeonEntryIntentDomainService(NoSaoFloors.Create());
        if (held is { } intent) real.Record(session, intent);
        return real.Authorize(session, dungeonId, mirror);
    }
    // What each created component was built from, so a driver handed only the component can still
    // reach the collaborators its test supplied alongside it.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object[]> suppliedTo = new();
    // Town moves go through the transit service; unless a test supplies one, it is built over the
    // same sessions, town areas, runtime and town rules the test did supply.
    private static Dfo.Server.Application.World.TownTransitDomainService Transit(List<object> values) => new(
        values.OfType<ISelectedSessionDomainService>().LastOrDefault() ?? Default<ISelectedSessionDomainService>(),
        values.OfType<ITownAreaDomainService>().LastOrDefault() ?? Default<ITownAreaDomainService>(),
        values.OfType<IOnlineCharacterRuntimeDomainService>().LastOrDefault() ?? Default<IOnlineCharacterRuntimeDomainService>(),
        values.OfType<ITownMovementDomainService>().LastOrDefault() ?? Default<ITownMovementDomainService>(),
        values.OfType<IEntryPlacementRuleService>().LastOrDefault() ?? Placement(values),
        values.OfType<Dfo.Server.Abstractions.Marriage.IMarriageHousingQueryDomainService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Marriage.IMarriageHousingQueryDomainService>(),
        values.OfType<Dfo.Server.Abstractions.Marriage.IMarriageHousingSessionDomainService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Marriage.IMarriageHousingSessionDomainService>(),
        new Dfo.Server.Application.Guilds.GuildHallAccessDomainService(
            values.OfType<Dfo.Server.Abstractions.Guilds.IGuildMembershipQueryDomainService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Guilds.IGuildMembershipQueryDomainService>(),
            values.OfType<IOnlineCharacterRuntimeDomainService>().LastOrDefault() ?? Default<IOnlineCharacterRuntimeDomainService>()),
        new(values.OfType<Dfo.Server.Abstractions.Content.ITownDefinitionSource>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Content.ITownDefinitionSource>(),
            values.OfType<IEntryPlacementRuleService>().LastOrDefault() ?? Placement(values)),
        values.OfType<ICharacterLocationDomainService>().LastOrDefault() ?? Default<ICharacterLocationDomainService>(),
        Stores(values),
        values.OfType<IChannelEntryDomainService>().LastOrDefault() ?? Default<IChannelEntryDomainService>(),
        new(new(false), Default<Dfo.Server.Abstractions.World.IContentGate>(),
            Default<Dfo.Server.Abstractions.Quests.ICharacterQuestLogDomainService>(),
            Default<IOnlineCharacterRuntimeDomainService>(), Default<ISelectedSessionDomainService>(), TimeProvider.System),
        values.OfType<Dfo.Server.Abstractions.World.IContentGate>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.World.IContentGate>(),
        values.OfType<ICharacterDomainService>().LastOrDefault() ?? Default<ICharacterDomainService>(),
        new(values.OfType<Dfo.Server.Abstractions.World.ITownAccessParticipant>().ToArray(),
            new(values.OfType<Dfo.Server.Abstractions.World.TownAccessRules>().ToArray())),
        new(values.OfType<Dfo.Server.Abstractions.World.TownAccessRules>().ToArray()),
        values.OfType<TimeProvider>().LastOrDefault() ?? TimeProvider.System,
        values.OfType<IEpicRoadAccessDomainService>().LastOrDefault() ?? Default<IEpicRoadAccessDomainService>(),
        values.OfType<Dfo.Server.Abstractions.World.ITownAreaChangeObserver>().ToArray());

    private static IExpertStoreDomainService Stores(List<object> values)
    {
        if (values.OfType<IExpertStoreDomainService>().LastOrDefault() is { } supplied) return supplied;
        var scope = values.OfType<Dfo.Server.Abstractions.Transactions.IDomainTransactionAccessor>().LastOrDefault()
            ?? TestRequired.TransactionScope();
        return new Dfo.Server.Application.Sessions.ExpertStoreDomainService(scope,
            values.OfType<Dfo.Server.Application.Activities.CharacterActivityStore>().LastOrDefault()
            ?? new Dfo.Server.Application.Activities.CharacterActivityStore(scope,
                values.OfType<ISelectedSessionDomainService>().LastOrDefault() ?? Default<ISelectedSessionDomainService>()));
    }
    // Placement reads content only through the town definitions a test supplies; its couple-room
    // rules are pure and answer without any.
    private static Dfo.Server.Application.World.EntryPlacementRuleService Placement(List<object> values) => new(
        values.OfType<Dfo.Server.Abstractions.Content.ITownDefinitionSource>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.Content.ITownDefinitionSource>(),
        values.OfType<Dfo.Server.Abstractions.Channel.ChannelEntryOptions>().LastOrDefault() ?? Dfo.Server.Abstractions.Channel.ChannelEntryOptions.Legacy, logger: Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Application.World.EntryPlacementRuleService>.Instance,
        new Dfo.Server.Application.World.TownAccessRuleTable(values.OfType<Dfo.Server.Abstractions.World.TownAccessRules>().ToArray()));
    /// <summary>The town-move service a test's town projection was built beside.</summary>
    internal static Dfo.Server.Application.World.TownTransitDomainService TownTransit(object? town, params object?[] extra) =>
        Transit(Complete([.. town is not null && suppliedTo.TryGetValue(town, out var values) ? values : [], .. extra]).ToList());
    // Handlers locate their dungeon through the occupancy registry. Unless a test supplies one, it
    // is read off the dungeon services the test did supply, so a placed member is never unregistered.
    private static DerivedDungeonParticipation Participation(List<object> values) => new(
        values.OfType<Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService>(),
        values.OfType<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>().LastOrDefault() ?? Default<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>(),
        values.OfType<IDungeonRunDomainService>().LastOrDefault() ?? Default<IDungeonRunDomainService>(),
        values.OfType<ISelectedSessionDomainService>().LastOrDefault());
    internal static object[] Complete(object?[] supplied)
    {
        var values = supplied.OfType<object>().ToList();
        foreach (var value in supplied)
        {
            if (value is IGameMessageSender sender) values.Add(new Outbox(sender));
            if (value is IEventService events) values.Add(new global::Dfo.Server.Testing.TestCommandProjections(events));
            if (value is ISelectedSessionDomainService sessions && !values.Any(candidate => candidate is IOnlineUserQueryDomainService))
                values.Add(new Users(sessions));
            if (value is INetworkConnectionCloser closer) values.Add(new Closures(closer));
        }
        if (!values.Any(value => value is bool)) values.Add(false);
        // Who stands where and the session's own position are one store; a runtime the test did not
        // supply is built over the town areas it did, so both answer the same placement.
        if (!values.Any(value => value is IOnlineCharacterRuntimeDomainService))
        {
            var areas = values.OfType<Dfo.Server.Abstractions.World.ITownAreaDomainService>().LastOrDefault();
            var locations = areas as Dfo.Server.Application.World.OnlineCharacterLocationDomainService
                ?? areas?.GetType().GetProperty("Locations")?.GetValue(areas) as Dfo.Server.Application.World.OnlineCharacterLocationDomainService;
            if (areas is null)
            {
                locations = new Dfo.Server.Application.World.OnlineCharacterLocationDomainService();
                values.Add(locations);
            }
            if (locations is not null)
                values.Add(new Dfo.Server.Application.Characters.OnlineCharacterRuntimeDomainService(TimeProvider.System, locations));
        }
        // The party reads where its members stand from the same town areas.
        if (!values.Any(value => value is Dfo.Server.Abstractions.Parties.IPartyService)
            && values.OfType<Dfo.Server.Abstractions.World.ITownAreaDomainService>().LastOrDefault() is { } partyAreas)
        {
            values.Add(new Dfo.Server.Application.Parties.PartyService(
                (Dfo.Server.Abstractions.Parties.IPartyMemberStatusDomainService)Default(typeof(Dfo.Server.Abstractions.Parties.IPartyMemberStatusDomainService)),
                new Dfo.Server.Application.Parties.PartyModeRuleService(), TimeProvider.System,
                (Dfo.Server.Abstractions.Parties.IPartyMemberSessionEndpointSource)Default(typeof(Dfo.Server.Abstractions.Parties.IPartyMemberSessionEndpointSource)),
                partyAreas));
        }
        return values.ToArray();
    }
    private static readonly HashSet<Type> EmptyWorldContracts =
    [
        typeof(Dfo.Server.Abstractions.World.IGuardianAltarDomainService),
        typeof(Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService),
        typeof(Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService),
        typeof(Dfo.Server.Abstractions.World.IDungeonRunDomainService),
        typeof(IOnlineCharacterRuntimeDomainService),
        typeof(Dfo.Server.Abstractions.Marriage.IMarriageHousingQueryDomainService),
        typeof(Dfo.Server.Abstractions.Marriage.IMarriageHousingSessionDomainService),
        typeof(Dfo.Server.Abstractions.Marriage.IMarriageQueryDomainService),
        typeof(Dfo.Server.Abstractions.World.ISaoTowerDomainService),
        typeof(Dfo.Server.Abstractions.World.ITauKingdomDomainService),
        typeof(Dfo.Server.Abstractions.World.IHalloweenTrainDomainService),
        typeof(Dfo.Server.Abstractions.World.ISouthernDaleDomainService),
        typeof(Dfo.Server.Abstractions.World.IDarkElfRuinsDomainService),
        typeof(Dfo.Server.Abstractions.World.ILostLandDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.IHerasDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.ICoupleDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.ISealedTreasureDomainService),
        typeof(Dfo.Server.Abstractions.World.IGoldSilverHornDomainService),
        typeof(Dfo.Server.Abstractions.World.IBeanstalkDungeonDomainService),
        typeof(IThreeKingdomsDungeonDomainService),
        typeof(IKronosDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.IRoundTableDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.IGiantDragonDomainService),
        typeof(Dfo.Server.Abstractions.World.IAltarDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.ITournamentDungeonDomainService),
        typeof(Dfo.Server.Abstractions.World.IDespairTowerDomainService),
        typeof(Dfo.Server.Abstractions.World.ILostLandDungeonDomainService),
    ];
    internal static T TownField<T>(object? town) where T : class =>
        town is null ? Default<T>() : TownDependencies(town).OfType<T>().LastOrDefault() ?? Default<T>();
    internal static IOnlineUserQueryDomainService NoOnline() => new NoUsers();
    internal static Dfo.Server.Abstractions.World.IDimensionDungeonDomainService NoDimension(Dfo.Server.Abstractions.World.IDungeonVisitDomainService visits) =>
        Create<Dfo.Server.Application.World.DimensionDungeonDomainService>(visits, new NoDimensionRules());
    internal static T Default<T>() => (T)Default(typeof(T));
    internal static IOnlineUserQueryDomainService QueryFor(ISelectedSessionDomainService sessions, Func<NetworkConnectionId, NetworkConnectionContext>? physical = null) => new Users(sessions, physical);
    internal static object Default(Type type)
    {
        if (type == typeof(Dfo.Server.Protocol.Game.ManagedEvents.ManagedEventClientProjection))
            return new Dfo.Server.Protocol.Game.ManagedEvents.ManagedEventClientProjection([],
                Default<Dfo.Server.Application.Transactions.IParticipantTransactionFence>());
        if (type == typeof(IHotTimePlayerDomainService))
            return TestRequired.Absent<IHotTimePlayerDomainService>((method, _) =>
                method.Name == nameof(IHotTimePlayerDomainService.ReadBuffAsync)
                    ? ValueTask.FromResult(default(HotTimeBuffState)) : null);
        if (type == typeof(Dfo.Server.Abstractions.Accounts.IAccountHonorDomainService)) return TestRequired.InitialHonor;
        if (type == typeof(Dfo.Server.Abstractions.Characters.IExperienceCapsuleDomainService)) return TestRequired.EmptyGrowthCapsule;
        if (type == typeof(IGrowthEquipmentDomainService))
            return TestRequired.Absent<IGrowthEquipmentDomainService>((method, _) => method.Name switch
            {
                nameof(IGrowthEquipmentDomainService.RecordLoginAsync) => ValueTask.CompletedTask,
                nameof(IGrowthEquipmentDomainService.StateAsync) => ValueTask.FromResult<GrowthEquipmentState?>(null),
                nameof(IGrowthEquipmentDomainService.RecordLevelGainAsync)
                    or nameof(IGrowthEquipmentDomainService.RecordClearAsync) => ValueTask.FromResult(false),
                _ => null,
            });
        // The component world has no active Lucky Pick season. Only its passive hooks are available.
        if (type == typeof(ILuckyPickDomainService))
            return TestRequired.Absent<ILuckyPickDomainService>((method, _) => method.Name switch
            {
                nameof(ILuckyPickDomainService.RecordLoginAsync)
                    or nameof(ILuckyPickDomainService.RecordClearAsync) => ValueTask.CompletedTask,
                nameof(ILuckyPickDomainService.ReadAsync) => ValueTask.FromResult<LuckyPickBoard?>(null),
                _ => null,
            });
        if (type == typeof(IPairPuzzleDomainService))
            return TestRequired.Absent<IPairPuzzleDomainService>((method, _) => method.Name switch
            {
                nameof(IPairPuzzleDomainService.RecordLoginAsync) => ValueTask.CompletedTask,
                nameof(IPairPuzzleDomainService.RecordClearAsync) => ValueTask.FromResult(false),
                nameof(IPairPuzzleDomainService.StateAsync) => ValueTask.FromResult<PairPuzzleState?>(null),
                _ => null,
            });
        if (type == typeof(Dfo.Server.Abstractions.Raids.IAntonRaidDomainService))
            return TestRequired.Absent<Dfo.Server.Abstractions.Raids.IAntonRaidDomainService>();
        if (type == typeof(Dfo.Server.Abstractions.Guilds.IGuildDungeonDomainService))
            return TestRequired.Absent<Dfo.Server.Abstractions.Guilds.IGuildDungeonDomainService>();
        if (type == typeof(ITreasureCityDomainService))
            return TestRequired.Absent<ITreasureCityDomainService>();
        if (type == typeof(Dfo.Server.Protocol.Game.AntonRaid.AntonRaidSquadProjection))
            return Create<Dfo.Server.Protocol.Game.AntonRaid.AntonRaidSquadProjection>();
        if (type == typeof(StreetAssaultBattleProjection))
            return Create<StreetAssaultBattleProjection>(
                new StreetAssaultResultNotices(TimeProvider.System),
                Create<StreetAssaultTownFlags>(new StreetAssaultTownFlagProbes(false, false)));
        if (type == typeof(Dfo.Server.Abstractions.Pvp.IPvpTotalMatchRepresentativeSwitchDomainService))
            return new Dfo.Server.Application.Pvp.PvpTotalMatchRepresentativeSwitchDomainService();
        if (type == typeof(Dfo.Server.Abstractions.Pvp.IPvpDailyMissionQueryDomainService))
            return TestRequired.Absent<Dfo.Server.Abstractions.Pvp.IPvpDailyMissionQueryDomainService>((method, _) =>
                method.Name == nameof(Dfo.Server.Abstractions.Pvp.IPvpDailyMissionQueryDomainService.CurrentAsync)
                    ? ValueTask.FromResult<IReadOnlyList<Dfo.Server.Abstractions.Pvp.PvpDailyMission>>([]) : null);
        if (type == typeof(ICommandProjections)) return new ArrivalOnlyProjections();
        if (type == typeof(IGothicPartyDungeonDomainService))
            return TestRequired.Absent<IGothicPartyDungeonDomainService>((method, _) =>
                method.Name == nameof(IGothicPartyDungeonDomainService.IsSelectionArea) ? (object)false : null);
        if (type == typeof(Dfo.Server.Protocol.Game.StateSynchronization.LotteryCounterExperimentOptions)) return new Dfo.Server.Protocol.Game.StateSynchronization.LotteryCounterExperimentOptions(false, 0, 0);
        if (type == typeof(Dfo.Server.Protocol.Game.MarriageProposal.MarriageEndProjection))
            return new Dfo.Server.Protocol.Game.MarriageProposal.MarriageEndProjection(null!, null!, null!, null!);
        if (type == typeof(Dfo.Server.Abstractions.Parties.IPartyService)) return new Dfo.Server.Application.Parties.PartyService(
            (Dfo.Server.Abstractions.Parties.IPartyMemberStatusDomainService)Default(typeof(Dfo.Server.Abstractions.Parties.IPartyMemberStatusDomainService)),
            new Dfo.Server.Application.Parties.PartyModeRuleService(), TimeProvider.System,
            (Dfo.Server.Abstractions.Parties.IPartyMemberSessionEndpointSource)Default(typeof(Dfo.Server.Abstractions.Parties.IPartyMemberSessionEndpointSource)),
            (Dfo.Server.Abstractions.World.ITownAreaDomainService)Default(typeof(Dfo.Server.Abstractions.World.ITownAreaDomainService)));
        if (type == typeof(Dfo.Server.Abstractions.World.ITownAreaDomainService)) return new Dfo.Server.Application.World.OnlineCharacterLocationDomainService();
        if (type == typeof(ISelectedSessionDomainService)) return TestSessions.Directory();
        if (type == typeof(Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry)) return new Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry();
        if (type == typeof(ISelectedCharacterCurrentViewDomainService)) return new NoCurrentView();
        if (type == typeof(Dfo.Server.Abstractions.World.ITownMovementDomainService)) return new EveryTown();
        // Every narrow dungeon run service is a view of the same empty run registry.
        if (EmptyWorldContracts.Contains(type) || type.IsInterface
            && typeof(Dfo.Server.Abstractions.World.IDungeonRunQueryDomainService).IsAssignableFrom(type))
            return DispatchProxy.Create(type, typeof(EmptyWorld));
        if (type == typeof(TimeProvider)) return TimeProvider.System;
        // A registered-collection dependency (hooks keyed by kind and the like) defaults to none registered.
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)) return Array.CreateInstance(type.GetGenericArguments()[0], 0);
        if (type == typeof(IOutboundOrdering)) return new Ordering();
        if (type == typeof(Dfo.Server.Protocol.Game.TownProjection.TownReturnProjection))
            return new Dfo.Server.Protocol.Game.TownProjection.TownReturnProjection(new ManagedEventClientProjection([], TestRequired.TransactionScope()));
        if (type == typeof(IPartyProjectionStateDomainService)) return new PartyProjectionStreamRegistry();
        if (type == typeof(Dfo.Server.Abstractions.World.IDungeonEntryIntentDomainService)) return new Dfo.Server.Application.World.DungeonEntryIntentDomainService(NoSaoFloors.Create());
        if (type == typeof(IEpicLootDomainService))
            return new Dfo.Server.Application.World.EpicLootDomainService(TimeProvider.System, new());
        if (type == typeof(Dfo.Server.Abstractions.Quests.IQuestQueryDomainService)) return new NoQuests();
        if (type == typeof(Dfo.Server.Abstractions.World.IDungeonCardPresentationControl)) return new CardSignals();
        if (type == typeof(Dfo.Server.Abstractions.World.IHellDungeonEntryDomainService)) return new NoHell();
        if (type == typeof(Dfo.Server.Abstractions.Inventory.IEpicBookDomainService)) return new NoEpicPieces();
        if (type == typeof(IWeaknessDomainService)) return new NoWeakness();
        if (type == typeof(ICommandWorkUnits)) return new Units();
        // A fence of its own, which only fences what is begun through this fresh scope. Unless a test supplies the
        // scope its work units and participants' transactions run on as the fence, the coordinator's fence blocks
        // nothing: a participant opening a transaction elsewhere passes unnoticed here. The structure tests keep
        // participants from reaching a boundary at all; a test about the fence itself supplies its scope.
        if (type == typeof(IParticipantTransactionFence)) return TestRequired.TransactionScope();
        if (type == typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody))
            return EntryBody();
        if (type == typeof(Dfo.Server.Abstractions.Pvp.IPvpRecordDomainService)) return new UntouchedPvpRecord();
        if (type == typeof(Dfo.Server.Abstractions.Pvp.IPvpTotalMatchTeamDomainService)) return new NoPvpTotalMatchTeam();
        if (type == typeof(ILogger)) return NullLogger.Instance;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ILogger<>))
            return typeof(NullLogger<>).MakeGenericType(type.GenericTypeArguments).GetField("Instance")!.GetValue(null)!;
        if (type.IsInterface) return DispatchProxy.Create(type, typeof(Unused));
        return Activator.CreateInstance(type) ?? throw new InvalidOperationException(type.FullName);
    }
    internal static T Field<T>(object instance) where T : class =>
        Fields(instance.GetType()).Select(field => field.GetValue(instance)).OfType<T>().Distinct(ReferenceEqualityComparer.Instance).Cast<T>().Single();
    private static IEnumerable<FieldInfo> Fields(Type? type) => type is null ? [] : type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Concat(Fields(type.BaseType));
    internal static object[] TownDependencies(object town) =>
        [.. suppliedTo.TryGetValue(town, out var values) ? values : [], .. town.GetType()
        .GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(field => field.GetValue(town))
        .OfType<object>()];
    /// <summary>Models an empty town's stall notices and refuses every other projection.</summary>
    internal sealed class ArrivalOnlyProjections : ICommandProjections
    {
        public ValueTask<NotificationDelivery> ProjectAsync<T>(NotificationAudience audience, T notification, CancellationToken cancellationToken = default)
            where T : class, INotification<T> => notification is PrivateStoreArrival or ExpertStoreArrival
                ? ValueTask.FromResult(new NotificationDelivery([]))
                : throw new InvalidOperationException($"The component fixture did not provide ICommandProjections.ProjectAsync for {typeof(T).Name}.");
    }
    public class Unused : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            throw new InvalidOperationException($"The component fixture did not provide {method?.DeclaringType?.Name}.{method?.Name}.");
    }
    internal sealed class CardSignals : Dfo.Server.Abstractions.World.IDungeonCardPresentationControl
    {
        internal readonly List<(string Phase, Dfo.Server.Data.Characters.CharacterId Character, DungeonRunId Run)> Calls = [];
        public void ScheduleAfterSettlement(SelectedSessionIdentity session, DungeonRunId run) => Calls.Add(("settled", session.CharacterId, run));
        public void ScheduleAutoFlip(SelectedSessionIdentity session, DungeonRunId run) => Calls.Add(("auto", session.CharacterId, run));
        public void Cancel(Dfo.Server.Data.Characters.CharacterId character, DungeonRunId run) => Calls.Add(("cancel", character, run));
    }
    /// <summary>A duel record no battle has touched: grade 0 at its lower bound.</summary>
    internal sealed class UntouchedPvpRecord : Dfo.Server.Abstractions.Pvp.IPvpRecordDomainService
    {
        public ValueTask<Dfo.Server.Abstractions.Pvp.PvpRecordView> ViewAsync(Dfo.Server.Data.Characters.CharacterId character,
            CancellationToken cancellationToken) => ValueTask.FromResult(new Dfo.Server.Abstractions.Pvp.PvpRecordView(0, 0, 0, 0, 100, 0, 0));
        public Dfo.Server.Abstractions.Pvp.PvpExperienceBand ExperienceBandOf(byte grade) => new(0, 100);
    }
    private sealed class NoPvpTotalMatchTeam : Dfo.Server.Abstractions.Pvp.IPvpTotalMatchTeamDomainService
    {
        public ValueTask<Dfo.Server.Abstractions.Pvp.PvpTotalMatchTeamView?> ReadAsync(
            Dfo.Server.Data.Accounts.AccountId account, CancellationToken cancellationToken) => ValueTask.FromResult<Dfo.Server.Abstractions.Pvp.PvpTotalMatchTeamView?>(null);

        public ValueTask<Dfo.Server.Abstractions.Pvp.PvpTotalMatchTeamRefusal> CheckNameAsync(
            SelectedSessionIdentity session, byte[] name, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<(Dfo.Server.Abstractions.Pvp.PvpTotalMatchTeamView? Team, Dfo.Server.Abstractions.Pvp.PvpTotalMatchTeamRefusal? Refusal)> SaveAsync(
            SelectedSessionIdentity session, byte[] name, System.Collections.Immutable.ImmutableArray<byte> positions,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
    private sealed class NoUsers : IOnlineUserQueryDomainService
    {
        public OnlineUserSnapshot GetRequired(OnlineUserId id) => throw new NotSupportedException();
        public bool TryGetByConnection(NetworkConnectionId id, out OnlineUserSnapshot? user) { user = null; return false; }
    }
    private sealed class NoHell : Dfo.Server.Abstractions.World.IHellDungeonEntryDomainService
    {
        public ValueTask<Dfo.Server.Abstractions.World.DungeonEntryAttempt> EnterManualAsync(Dfo.Server.Abstractions.World.DungeonEntryContext context, CancellationToken token) =>
            ValueTask.FromResult(Dfo.Server.Abstractions.World.DungeonEntryAttempt.Refused(Dfo.Server.Abstractions.World.DungeonEntryFailure.HellUnavailable));
        public ValueTask<Dfo.Server.Abstractions.World.DungeonEntryAttempt> EnterRandomAsync(Dfo.Server.Abstractions.World.DungeonEntryContext context, CancellationToken token) => EnterManualAsync(context, token);
    }
    private sealed class NoDimensionRules : Dfo.Server.Abstractions.World.IDimensionDungeonRuleService
    {
        public bool IsDimension(int dungeon) => false;
        public int Initialize() => throw new NotSupportedException();
        public Dfo.Server.Abstractions.UsageQuotas.DimensionQuotaSnapshot Snapshot(DateOnly period, int used, int bonus = 0) => throw new NotSupportedException();
        public bool HasMonsterReward(Dfo.Server.Abstractions.World.MonsterDropRequest request) => false;
        public Dfo.Server.Abstractions.World.DimensionChroniclePool MergePartyPools(IEnumerable<(int Job, int GrowType)> careers) => throw new NotSupportedException();
        public IReadOnlyList<Dfo.Server.Abstractions.World.RolledDrop> DrawMonster(Dfo.Server.Abstractions.World.MonsterDropRequest request, ulong seed,
            Dfo.Server.Abstractions.World.DimensionChroniclePool? partyPool = null) => throw new NotSupportedException();
        public Dfo.Server.Abstractions.World.ClearRewardCardFace? DrawCard(int dungeon, Dfo.Server.Abstractions.World.ClearRewardCardFace ordinary, ulong seed) => throw new NotSupportedException();
    }
    private sealed class NoWeakness : IWeaknessDomainService
    {
        public Dfo.Server.Abstractions.Activities.CharacterActivity? RecoveryConflict(Dfo.Server.Data.World.SelectedSessionIdentity session) => null;
        public IWeakness For(Dfo.Server.Data.Characters.CharacterId character) => new Zero();
        public TimeSpan RecoveryInterval => TimeSpan.FromSeconds(1);
        public IReadOnlyList<Dfo.Server.Data.Characters.CharacterId> AdvanceRecovery() => throw new NotSupportedException();
        private sealed class Zero : IWeakness
        {
            public byte Value => 0;
            public ValueTask<int> RecoveryGoldCost(CancellationToken token = default) => throw new NotSupportedException();
            public ValueTask SetWeakness() => throw new NotSupportedException();
            public void Recover() => throw new NotSupportedException();
            public void PauseRecovery() => throw new NotSupportedException();
            public void ResumeRecovery() => throw new NotSupportedException();
        }
    }
    private sealed class NoCurrentView : ISelectedCharacterCurrentViewDomainService
    {
        public ValueTask<Dfo.Server.Data.Game.SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken token) =>
            ValueTask.FromResult<Dfo.Server.Data.Game.SelectCharacterResult?>(null);
    }
    private sealed class EveryTown : Dfo.Server.Abstractions.World.ITownMovementDomainService
    {
        public ValueTask<bool> DeclaresAreaAsync(int town, int area, CancellationToken token) => ValueTask.FromResult(true);
        public ValueTask<bool> SharesTownPresenceAsync(int town, int area, CancellationToken token) => ValueTask.FromResult(true);
        public ValueTask<bool> CanEnterTownAsync(Dfo.Server.Data.Channel.ChannelEntryIdentity channel, int town, CancellationToken token) => ValueTask.FromResult(true);
    }
    private sealed class NoQuests : Dfo.Server.Abstractions.Quests.IQuestQueryDomainService
    {
        public ValueTask<IReadOnlyList<Dfo.Server.Abstractions.Quests.AcceptedQuestState>> ReadAcceptedAsync(
            Dfo.Server.Data.Accounts.AccountId account, Dfo.Server.Data.Characters.CharacterId character, CancellationToken token) =>
            ValueTask.FromResult<IReadOnlyList<Dfo.Server.Abstractions.Quests.AcceptedQuestState>>([]);
        public ValueTask<Dfo.Server.Data.World.AvailableQuestEntryState> ReadAvailableAsync(Dfo.Server.Data.Accounts.AccountId account,
            Dfo.Server.Data.Characters.CharacterId character, CancellationToken token) => throw new NotSupportedException();
        public bool IsCycleClear(Dfo.Server.Abstractions.World.DungeonRunState? run) =>
            Dfo.Server.Application.Quests.CycleQuestSubmission.IsCycleClear(run);
        public bool CanSubmitCycleQuest(Dfo.Server.Abstractions.World.DungeonRunState? run,
            IReadOnlyList<Dfo.Server.Abstractions.Quests.AcceptedQuestState> accepted) =>
            Dfo.Server.Application.Quests.CycleQuestSubmission.IsReady(run, accepted);
    }
    public class EmptyWorld : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.DeclaringType == typeof(IDarkElfRuinsDomainService))
            {
                if (method.Name == nameof(IDarkElfRuinsDomainService.SelectionAsync))
                    return ValueTask.FromResult(new DarkElfRuinsSelection(0, 0, 1, 0, []));
                if (method.Name == nameof(IDarkElfRuinsDomainService.RecoverRewardsAsync)) return ValueTask.CompletedTask;
            }
            if (method!.DeclaringType == typeof(IDespairTowerDomainService) && method.Name == nameof(IDespairTowerDomainService.ReadStatusAsync))
                return ValueTask.FromResult(new DespairTowerStatus(1, 0, []));
            if (method.DeclaringType == typeof(ISaoTowerDomainService) && method.Name == nameof(ISaoTowerDomainService.ReadStatusAsync))
                return ValueTask.FromResult<SaoTowerProgress?>(null);
            if (method.Name is "SupportsDungeonAsync" or "PositionOf" or "IsTower" or "Find" or "ReturnFor" or "IsInTower" or "Supports" or "CanLeaveAsync" or "CanCrossAsync" or "AppearanceAsync" or "InstanceAsync" or "ReadAsync" or "QueryAsync" or "CloseExact")
            {
                if (method.Name is "CanLeaveAsync" or "CanCrossAsync") return ValueTask.FromResult(true);
                if (method.ReturnType == typeof(void)) return null;
                return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
            }
            throw new InvalidOperationException($"The empty component world cannot execute {method.Name}.");
        }
    }
    internal static T Decorate<T>(T original, Func<MethodInfo, object?[], (bool Handled, object? Result)> intercept) where T : class
    {
        var proxy = DispatchProxy.Create<T, Forward>();
        ((Forward)(object)proxy).Original = original;
        ((Forward)(object)proxy).Intercept = intercept;
        return proxy;
    }
    public class Forward : DispatchProxy
    {
        internal object Original = null!;
        internal Func<MethodInfo, object?[], (bool Handled, object? Result)> Intercept = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            var decision = Intercept(method!, args!);
            if (decision.Handled) return decision.Result;
            try { return method!.Invoke(Original, args); }
            catch (TargetInvocationException error) when (error.InnerException is not null)
            { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        }
    }
    internal sealed class Outbox(IGameMessageSender sender) : IGameCommandOutbox
    {
        public ValueTask RegisterCmdAsync(NetworkConnectionId id, IGameCmdMessage message, CancellationToken token) => sender.SendCmdAsync(id, message, token);
        public ValueTask RegisterNotiAsync(NetworkConnectionId id, IGameNotiMessage message, CancellationToken token) => sender.SendNotiAsync(id, message, token);
        public ValueTask RegisterBatchAsync(NetworkConnectionContext context, IReadOnlyList<IGameServerMessage> messages, CancellationToken token) => sender.SendBatchAsync(context, messages, token);
        public ValueTask RegisterExplicitAsync(NetworkConnectionId id, GameExplicitMessageDelivery delivery, CancellationToken token) => sender.SendExplicitAsync(id, delivery, token);
    }
    internal sealed class Closures(INetworkConnectionCloser closer) : ICommandConnectionClosures
    {
        public ValueTask RequestCloseAsync(NetworkConnectionContext context, CancellationToken token) => closer.RequestCloseExactAsync(context, token);
        public ValueTask ResolveAndRequestCloseAsync(NetworkConnectionId id, CancellationToken token) => closer.RequestCloseAsync(id, token);
    }
    // Fixtures with no epic-piece catalog must still distinguish ordinary items from pieces.
    private sealed class NoEpicPieces : Dfo.Server.Abstractions.Inventory.IEpicBookDomainService
    {
        public EpicPieceDefinition? FindPiece(int id) => null;
        public ValueTask<EpicPieceAddition> AddPiecesAsync(Dfo.Server.Data.Accounts.AccountId account, int id, int count, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<EpicPieceBalance>> GetBalancesAsync(Dfo.Server.Data.Accounts.AccountId account, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<EpicBookEntry>> GetBookAsync(Dfo.Server.Data.Accounts.AccountId account, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<EpicPieceBalance?> TrySpendPiecesAsync(Dfo.Server.Data.Accounts.AccountId account, int id, int count, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask InitializeAsync(CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Users(ISelectedSessionDomainService sessions, Func<NetworkConnectionId, NetworkConnectionContext>? physical = null) : IOnlineUserQueryDomainService
    {
        // Pure component worlds still need stable physical identity throughout one connection generation.
        private readonly Dictionary<(NetworkConnectionId Id, long Generation), OnlineUserSnapshot> users = [];
        public OnlineUserSnapshot GetRequired(OnlineUserId id) => users.Values.Single(user => user.OnlineUserId == id);
        public bool TryGetByConnection(NetworkConnectionId id, out OnlineUserSnapshot? user)
        {
            var session = sessions.FindByConnection(id);
            if (session is null) { user = null; return false; }
            var key = (id, session.ConnectionGeneration);
            if (!users.TryGetValue(key, out var existing))
                existing = new(OnlineUserId.New(), physical?.Invoke(id) ?? new(id, NetworkEndpointKind.Game, session.ListenerPort), session.AccountId,
                    session.CharacterId, OnlineUserState.CharacterActive, session.ConnectionGeneration);
            user = existing with { AccountId = session.AccountId, CurrentCharacterId = session.CharacterId };
            users[key] = user;
            return true;
        }
    }
    private sealed class Ordering : IOutboundOrdering
    {
        public IOutboundOrderingScope Begin(string name, OutboundDelivery delivery) => new Scope(delivery);
        private sealed class Scope(OutboundDelivery delivery) : IOutboundOrderingScope
        { public OutboundDelivery Delivery { get; set; } = delivery; public void Dispose() { } }
    }
    internal sealed class Units : ICommandWorkUnits
    {
        public async ValueTask<T> WriteAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, CancellationToken token = default) where T : notnull
        {
            var request = context.Request ?? throw new InvalidOperationException("A component command needs explicit input.");
            var tx = new DomainTransaction();
            var unit = new CommandWorkUnit(tx, request, new Owners(declaration.FootprintOwners ?? declaration.Participants.Select(value => value.Session).ToArray()));
            try { var result = await action(unit, token); await tx.CommitAsync(token); return result; }
            catch { if (!tx.IsSettled) await tx.RollbackAsync(); throw; }
            finally { unit.Close(); }
        }
        public ValueTask<CommandWriteResult<T>> WriteResultAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, CancellationToken token = default) where T : notnull => throw new NotSupportedException();
        public ValueTask<T> ReadOnlyAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CancellationToken, ValueTask<T>> action, CancellationToken token = default) where T : notnull => action(token);
        private sealed class Owners(IReadOnlyList<SelectedSessionIdentity> owners) : IEffectFootprintRecorder
        {
            public void DemandEffects(EffectFootprintOwner owner) { if (owner.Session is { } session) DemandActive(session); }
            public void DemandActive(SelectedSessionIdentity owner) { if (!owners.Contains(owner)) throw new InvalidOperationException("Undeclared fixture owner."); }
            public void RecordEffects(EffectFootprintOwner owner, IReadOnlyList<AppliedEffect> applied) => DemandEffects(owner);
            public void RecordInventorySlots(SelectedSessionIdentity owner, IReadOnlyList<BusinessSlot> slots) => DemandActive(owner);
            public void RecordRentalState(SelectedSessionIdentity owner) => DemandActive(owner);
        }
    }
}

// Component fixtures adapt a controlled event service; production consumes ICommandProjections directly.
internal sealed class TestCommandProjections(IEventService events) : ICommandProjections
{
    public ValueTask<NotificationDelivery> ProjectAsync<T>(NotificationAudience audience, T notification, CancellationToken cancellationToken = default)
        where T : class, INotification<T> => events.ProjectAsync(audience, notification, cancellationToken);
}
