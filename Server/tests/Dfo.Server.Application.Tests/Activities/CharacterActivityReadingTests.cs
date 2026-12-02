using System.Reflection;
using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// spec-005 AC-003 and RQ-008, without a world: the current-session restriction, a narrow caller's reader check, which
/// owners an admission asks, that the readers answer every kind once, that nothing here holds state, and that the boss
/// tower seat is read through <c>IsInTower</c> alone.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CharacterActivityReadingTests
{
    private static readonly SelectedSessionIdentity Current = SelectedSessionIdentity.Create(new(1), new(1), new("activity-1"), 2, 10011);
    private static readonly SelectedSessionIdentity Older = Current with { ConnectionGeneration = 1 };

    /// <summary>Every owner writes the activity store, so every kind a reader answers is checked against it.</summary>
    [Fact]
    public void Every_kind_is_compared_with_the_activity_store() =>
        Assert.Equal(CharacterActivityReading.All, CharacterActivityReading.Compared);

    [Fact]
    public void A_session_that_is_not_its_accounts_current_selection_holds_nothing_and_no_owner_is_asked()
    {
        var seat = new FakeReader(DuelSeat, DuelSeat);
        var reading = Reading(Current, seat);

        Assert.Equal(None, reading.Read(Older, CharacterActivityReading.All, [seat]));
        Assert.Null(reading.Conflict(ActivityAdmission.PartyDuelSeat, Older, seat));
        Assert.Equal(0, seat.Calls);
        Assert.Equal(None, Reading(null).Read(Current, CharacterActivityReading.All, [seat]));

        Assert.Equal(DuelSeat, reading.Read(Current, CharacterActivityReading.All, [seat]));
        Assert.Equal(DuelSeat, reading.Conflict(ActivityAdmission.PartyDuelSeat, Current, seat));
    }

    [Fact]
    public void Only_the_readers_of_wanted_kinds_are_asked_and_only_wanted_kinds_are_answered()
    {
        var participation = new FakeReader(Dungeon, OrdinaryDungeon);
        var seat = new FakeReader(DuelSeat | PracticeDuelSeat, DuelSeat | PracticeDuelSeat);
        var trade = new FakeReader(TradeUnaccepted | TradeAccepted, TradeAccepted);

        Assert.Equal(PracticeDuelSeat, Reading(Current, participation, seat, trade).Read(Current, PracticeDuelSeat, [participation, seat, trade]));
        Assert.Equal((0, 1, 0), (participation.Calls, seat.Calls, trade.Calls));

        // An admission asks only the owners its row names: the stackable row names the practice seat alone.
        Assert.Equal(PracticeDuelSeat, Reading(Current, participation, seat, trade).Conflict(ActivityAdmission.StackableItemUse, Current, participation, seat, trade));
        Assert.Equal((0, 2, 0), (participation.Calls, seat.Calls, trade.Calls));

        // The row's first kind is held, so nothing after it is asked.
        Assert.Equal(OrdinaryDungeon, Reading(Current, participation, seat, trade).Conflict(ActivityAdmission.CareerChange, Current, participation, seat, trade));
        Assert.Equal((1, 2, 0), (participation.Calls, seat.Calls, trade.Calls));
    }

    /// <summary>
    /// An admission asks in the row's order and stops at the first conflict, as the judgements it replaces did; an owner
    /// answering several kinds of the row is asked once.
    /// </summary>
    [Fact]
    public void An_admission_asks_in_row_order_and_no_reader_after_the_first_conflict()
    {
        var participation = new FakeReader(Dungeon, None);
        var seat = new FakeReader(DuelSeat | PracticeDuelSeat, DuelSeat);
        var trade = new FakeReader(TradeUnaccepted | TradeAccepted, TradeAccepted);

        Assert.Equal(DuelSeat, Reading(Current, trade, seat, participation).Conflict(ActivityAdmission.CareerChange, Current, trade, seat, participation));
        Assert.Equal((1, 1, 0), (participation.Calls, seat.Calls, trade.Calls));

        // Three participation kinds, one owner: asked once. The street assault row names both trade kinds: asked once.
        var run = new FakeReader(OrdinaryRun, OrdinaryRun);
        Assert.Equal(OrdinaryRun, Reading(Current, run).Conflict(ActivityAdmission.BossTowerEntry, Current, participation, run));
        Assert.Equal((1, 1), (participation.Calls, run.Calls));
        Assert.Equal(TradeAccepted, Reading(Current, trade).Conflict(ActivityAdmission.StreetAssaultInvitation, Current,
            new FakeReader(DuelSeat | PracticeDuelSeat, None), trade));
        Assert.Equal(1, trade.Calls);

        // Nothing held: every reader the row names is asked once, and nothing else.
        var empty = new FakeReader(Dungeon, None);
        var otherRun = new FakeReader(OrdinaryRun, None);
        var store = new FakeReader(ExpertStoreOfSession | ExpertStoreOfCharacter, None);
        var unasked = new FakeReader(DuelSeat | PracticeDuelSeat, DuelSeat);
        Assert.Null(Reading(Current).Conflict(ActivityAdmission.GuardianAltarOpening, Current, empty, otherRun, store, unasked));
        Assert.Equal((1, 1, 1, 0), (empty.Calls, otherRun.Calls, store.Calls, unasked.Calls));
    }

    [Fact]
    public void A_narrow_caller_without_a_reader_for_a_kind_of_its_row_is_a_program_error()
    {
        var participation = new FakeReader(Dungeon, None);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            Reading(Current).Conflict(ActivityAdmission.DungeonEntry, Current, participation));

        Assert.Contains(nameof(IllusionTowerSeat), refused.Message);
        Assert.Equal(0, participation.Calls);
        Assert.Null(Reading(Current).Conflict(ActivityAdmission.TownItemAction, Current, participation));
    }

    /// <summary>
    /// Two readers answering the same kind is a program error even when the row does not name that kind: the admission
    /// would ask only the first, so the answer would hang on the order the caller hands them in.
    /// </summary>
    [Fact]
    public void A_narrow_caller_handing_in_overlapping_readers_is_a_program_error()
    {
        var store = new FakeReader(ExpertStoreOfSession | ExpertStoreOfCharacter, None);
        var other = new FakeReader(ExpertStoreOfCharacter, ExpertStoreOfCharacter);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            Reading(Current).Conflict(ActivityAdmission.ExpertMachineMaintenance, Current, store, other));
        Assert.Contains(nameof(ExpertStoreOfCharacter), refused.Message);
        Assert.Throws<InvalidOperationException>(() =>
            Reading(Current).Conflict(ActivityAdmission.PrivateStoreOpening, Current, store, new FakeReader(Dungeon, None), new FakeReader(OrdinaryDungeon, None)));
        Assert.Equal((0, 0), (store.Calls, other.Calls));

        Assert.Null(Reading(Current).Conflict(ActivityAdmission.ExpertMachineMaintenance, Current, store, new FakeReader(Dungeon, OrdinaryDungeon)));
    }

    [Fact]
    public void The_full_set_must_answer_every_kind_exactly_once()
    {
        Assert.Throws<InvalidOperationException>(() => CharacterActivityReading.Complete([new FakeReader(CharacterActivityReading.All & ~RaidRecruitment, None)]));
        Assert.Throws<InvalidOperationException>(() => CharacterActivityReading.Complete(
            [new FakeReader(CharacterActivityReading.All, None), new FakeReader(OrdinaryRun, None)]));
        Assert.Single(CharacterActivityReading.Complete([new FakeReader(CharacterActivityReading.All, None)]));
    }

    /// <summary>The readers the domain registers answer every kind once; the full query would refuse to build otherwise.</summary>
    [Fact]
    public void The_registered_readers_answer_every_kind_once()
    {
        var readers = ReaderTypes();

        Assert.Equal(11, readers.Length);
        // Kinds is a constant of the type, so an instance without its owner can say it.
        var complete = CharacterActivityReading.Complete(readers.Select(type => (ICharacterActivityReader)RuntimeHelpers.GetUninitializedObject(type)));
        Assert.Equal(readers.Length, complete.Length);
        Assert.Equal(16, Enum.GetValues<CharacterActivity>().Count(kind => kind != None && ((int)kind & ((int)kind - 1)) == 0));
    }

    /// <summary>
    /// Nothing in the activity domain keeps state but the activity store: every other field holds an owner, a reader
    /// set, the reading, the store or a constant table, and every field but a captured constructor parameter is readonly.
    /// </summary>
    /// <remarks>
    /// The compiler leaves a captured primary-constructor parameter writable; <see cref="Execution.GameplayStateCensusTests"/>
    /// reads the IL for a store to one, which this does not repeat. The store's own state is a gameplay write entry,
    /// held by <see cref="Execution.GameplayWriteEntryTableTests"/> instead.
    /// </remarks>
    [Fact]
    public void No_activity_type_holds_mutable_state()
    {
        var types = typeof(CharacterActivityReading).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(CharacterActivityReading).Namespace && !type.IsInterface && !type.IsEnum
                && !type.IsDefined(typeof(CompilerGeneratedAttribute), false)
                && type != typeof(CharacterActivityStore) && type.DeclaringType != typeof(CharacterActivityStore)).ToArray();
        Assert.Contains(typeof(CharacterActivityQuery), types);
        Assert.Contains(typeof(CharacterActivityAdmission), types);

        var fields = types.SelectMany(type => type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(field => !field.IsLiteral).Select(field => (type, field))).ToArray();
        Assert.NotEmpty(fields);
        Assert.All(fields, entry =>
        {
            var (type, field) = entry;
            var captured = field.Name.StartsWith('<') && field.Name.EndsWith(">P", StringComparison.Ordinal);
            Assert.True(field.IsInitOnly || captured, $"{type.Name}.{field.Name} is writable");
            var held = field.FieldType;
            Assert.True(held.IsInterface || held.IsValueType || held == typeof(string) || held == typeof(CharacterActivityReading)
                || held == typeof(CharacterActivityStore)
                || held.Namespace?.StartsWith("System.Collections.Frozen", StringComparison.Ordinal) == true,
                $"{type.Name}.{field.Name} holds {held.Name}");
        });
    }

    /// <summary>
    /// AC-003: the boss tower seat is read through <c>IsInTower</c> and nothing else; the tower's <c>Find(session)</c> would
    /// enlist the session and its run into a writable transaction's commit check.
    /// </summary>
    [Fact]
    public void The_boss_tower_seat_is_read_through_is_in_tower_alone()
    {
        var calls = new List<string>();
        var tower = Recording.Of<IBossTowerDomainService>((method, args) =>
        {
            calls.Add(method.Name);
            return method.Name == nameof(IBossTowerDomainService.IsInTower)
                ? Equals(args[0], Current.CharacterId)
                : throw new InvalidOperationException($"The boss tower seat reader called {method.Name}.");
        });

        Assert.Equal(BossTowerSeat, new BossTowerSeatActivityReader(tower).Read(Current));
        Assert.Equal(None, new BossTowerSeatActivityReader(tower).Read(Current with { CharacterId = new(9) }));
        Assert.Equal([nameof(IBossTowerDomainService.IsInTower), nameof(IBossTowerDomainService.IsInTower)], calls);
    }

    [Theory]
    [InlineData(null, None)]
    [InlineData(DungeonParticipationMode.Ordinary, OrdinaryDungeon)]
    [InlineData(DungeonParticipationMode.IllusionTower, IllusionTowerDungeon)]
    [InlineData(DungeonParticipationMode.BossTower, BossTowerDungeon)]
    public void The_participation_reader_answers_the_mode(DungeonParticipationMode? mode, CharacterActivity expected)
    {
        var participation = Recording.Of<IDungeonParticipationDomainService>((method, args) =>
            method.Name == nameof(IDungeonParticipationDomainService.Find) && Equals(args[0], Current.CharacterId) && mode is { } held
                ? new DungeonParticipationOwner(held, Guid.NewGuid())
                : null);

        Assert.Equal(expected, new DungeonParticipationActivityReader(participation).Read(Current));
    }

    [Theory]
    [InlineData(false, false, None)]
    [InlineData(true, false, TradeUnaccepted)]
    [InlineData(true, true, TradeAccepted)]
    public void The_trade_reader_splits_by_acceptance(bool trading, bool accepted, CharacterActivity expected)
    {
        var trade = Recording.Of<IPlayerTradeSession>((method, _) =>
            method.Name == "get_" + nameof(IPlayerTradeSession.Accepted) ? accepted : throw new NotSupportedException(method.Name));
        var trades = Recording.Of<IPlayerTradeDomainService>((method, args) =>
            method.Name == nameof(IPlayerTradeDomainService.Find) && Equals(args[0], Current) && trading ? trade : null);

        Assert.Equal(expected, new TradeActivityReader(trades).Read(Current));
    }

    [Theory]
    [InlineData(false, false, None)]
    [InlineData(false, true, ExpertStoreOfCharacter)]
    [InlineData(true, true, ExpertStoreOfSession | ExpertStoreOfCharacter)]
    public void The_expert_store_reader_asks_both_keys(bool bySession, bool byCharacter, CharacterActivity expected)
    {
        var stores = Recording.Of<IExpertStoreDomainService>((method, args) => (method.Name, args[0]) switch
        {
            (nameof(IExpertStoreDomainService.HasOpenStore), SelectedSessionIdentity session) => session == Current && bySession,
            (nameof(IExpertStoreDomainService.HasOpenStore), CharacterId character) => character == Current.CharacterId && byCharacter,
            _ => throw new NotSupportedException(method.Name),
        });

        Assert.Equal(expected, new ExpertStoreActivityReader(stores).Read(Current));
    }

    private static Type[] ReaderTypes()
    {
        var services = new ServiceCollection().AddActivities();
        return services.Select(descriptor => descriptor.ServiceType)
            .Where(type => type.IsClass && typeof(ICharacterActivityReader).IsAssignableFrom(type)).Distinct().ToArray();
    }

    /// <summary>The reading for which <paramref name="current"/> is the only selection, its store holding what <paramref name="held"/> hold for it.</summary>
    /// <remarks>The fakes stand in for owners, so their occupancy is written to the store as the owners would write it.</remarks>
    private static CharacterActivityReading Reading(SelectedSessionIdentity? current, params FakeReader[] held)
    {
        var sessions = Recording.Of<ISelectedSessionDomainService>((method, args) =>
            method.Name == nameof(ISelectedSessionDomainService.Find) && args[0] is AccountId account
                ? current is not null && current.AccountId == account ? current : null
                : throw new NotSupportedException(method.Name));
        var store = new CharacterActivityStore(TestRequired.TransactionScope(), sessions);
        TestGameplay.Run(() =>
        {
            foreach (var kinds in held.Select(fake => fake.Held))
            {
                if ((kinds & CharacterActivityKeys.ByCharacter) is var byCharacter and not None)
                    store.Hold(byCharacter, Current.CharacterId, Current, ActivityWrite.Immediate);
                if ((kinds & CharacterActivityKeys.BySession) is var bySession and not None)
                    store.Hold(bySession, Current, ActivityWrite.Immediate);
            }
        });
        return new(sessions, store);
    }

    private sealed class FakeReader(CharacterActivity kinds, CharacterActivity held) : ICharacterActivityReader
    {
        public int Calls { get; private set; }

        public CharacterActivity Kinds => kinds;

        public CharacterActivity Held => held;

        public CharacterActivity Read(SelectedSessionIdentity session)
        {
            Calls++;
            return held;
        }
    }

    /// <summary>An owner stand-in that answers each call through a handler, so a test sees exactly what is asked.</summary>
    public class Recording : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?> handler = (method, _) => throw new NotSupportedException(method.Name);

        public static T Of<T>(Func<MethodInfo, object?[], object?> handler) where T : class
        {
            var proxy = Create<T, Recording>();
            ((Recording)(object)proxy).handler = handler;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => handler(targetMethod!, args ?? []);
    }
}
