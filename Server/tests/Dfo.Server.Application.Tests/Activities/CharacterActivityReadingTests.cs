using System.Reflection;
using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// The reading over the activity store, without a world: every kind answered from its entry, the current-session
/// restriction, the row order of an admission, the exact holder of a kind keyed by session, and that nothing here
/// holds state.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CharacterActivityReadingTests
{
    private static readonly SelectedSessionIdentity Current = SelectedSessionIdentity.Create(new(1), new(1), new("activity-1"), 2, 10011);
    private static readonly SelectedSessionIdentity Older = Current with { ConnectionGeneration = 1 };

    public static TheoryData<CharacterActivity> Kinds { get; } = [.. Enum.GetValues<CharacterActivity>()
        .Where(kind => (CharacterActivityReading.All & kind) == kind && kind != None && ((int)kind & ((int)kind - 1)) == 0)];

    [Fact]
    public void There_are_sixteen_kinds() => Assert.Equal(16, System.Numerics.BitOperations.PopCount((uint)CharacterActivityReading.All));

    /// <summary>Each kind is answered from its own entry, and only it: by the query, by the reading, and by no other kind.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_kind_is_held_exactly_while_its_entry_is(CharacterActivity kind)
    {
        var (reading, store) = Reading(Current);
        var query = new CharacterActivityQuery(reading);
        Assert.Equal(None, query.Of(Current));

        TestGameplay.Run(() => Hold(store, kind, Current));
        Assert.Equal(kind, query.Of(Current));
        Assert.Equal(kind, reading.Read(Current, kind));
        Assert.Equal(None, reading.Read(Current, CharacterActivityReading.All & ~kind));

        TestGameplay.Run(() => Drop(store, kind, Current));
        Assert.Equal(None, query.Of(Current));
    }

    /// <summary>
    /// A session that is not its account's current selection holds nothing, an older generation included, even while
    /// its character's entries stand; an admission asked for it finds no conflict.
    /// </summary>
    [Fact]
    public void A_session_that_is_not_its_accounts_current_selection_holds_nothing()
    {
        var (reading, store) = Reading(Current);
        TestGameplay.Run(() =>
        {
            Hold(store, DuelSeat, Current);
            Hold(store, TradeAccepted, Current);
        });

        Assert.Equal(None, reading.Read(Older, CharacterActivityReading.All));
        Assert.Null(reading.Conflict(ActivityAdmission.CareerChange, Older));
        Assert.Equal(DuelSeat | TradeAccepted, reading.Read(Current, CharacterActivityReading.All));
        Assert.Equal(DuelSeat, reading.Conflict(ActivityAdmission.CareerChange, Current));

        var (unselected, unselectedStore) = Reading(null);
        TestGameplay.Run(() => Hold(unselectedStore, DuelSeat, Current));
        Assert.Equal(None, unselected.Read(Current, CharacterActivityReading.All));
        Assert.Null(unselected.Conflict(ActivityAdmission.PartyDuelSeat, Current));
    }

    /// <summary>
    /// A kind keyed by session is held only by the exact session that holds it: an older generation's trade is not the
    /// current one's, while a kind keyed by character is the character's whoever holds it.
    /// </summary>
    [Fact]
    public void A_kind_keyed_by_session_answers_only_its_exact_holder()
    {
        var (reading, store) = Reading(Current);
        TestGameplay.Run(() =>
        {
            store.Hold(TradeAccepted, Older, ActivityWrite.Immediate);
            store.Hold(DuelSeat, Current.CharacterId, Older, ActivityWrite.Immediate);
        });

        Assert.Equal(DuelSeat, reading.Read(Current, CharacterActivityReading.All));
        Assert.Equal(TradeAccepted, store.Read(Older, TradeAccepted));

        TestGameplay.Run(() => store.Drop(DuelSeat, Current.CharacterId, ActivityWrite.Immediate));
        Assert.Null(reading.Conflict(ActivityAdmission.StreetAssaultInvitation, Current));
        TestGameplay.Run(() => store.Hold(TradeAccepted, Current, ActivityWrite.Immediate));
        Assert.Equal(TradeAccepted, reading.Conflict(ActivityAdmission.StreetAssaultInvitation, Current));
    }

    /// <summary>
    /// An admission answers the first kind of its row the session holds, in the row's order, as the judgements it
    /// replaces did; a held kind its row does not name is no conflict.
    /// </summary>
    [Fact]
    public void An_admission_answers_the_first_held_kind_in_row_order()
    {
        var (reading, store) = Reading(Current);
        Assert.Null(reading.Conflict(ActivityAdmission.CareerChange, Current));

        TestGameplay.Run(() => Hold(store, TradeAccepted, Current));
        Assert.Equal(TradeAccepted, reading.Conflict(ActivityAdmission.CareerChange, Current));
        TestGameplay.Run(() => Hold(store, DuelSeat, Current));
        Assert.Equal(DuelSeat, reading.Conflict(ActivityAdmission.CareerChange, Current));
        TestGameplay.Run(() => Hold(store, BossTowerDungeon, Current));
        Assert.Equal(BossTowerDungeon, reading.Conflict(ActivityAdmission.CareerChange, Current));

        // The stackable row names the practice seat alone; the boss tower entry row names the run before the participation.
        Assert.Null(reading.Conflict(ActivityAdmission.StackableItemUse, Current));
        Assert.Equal(BossTowerDungeon, reading.Conflict(ActivityAdmission.BossTowerEntry, Current));
        TestGameplay.Run(() => Hold(store, OrdinaryRun, Current));
        Assert.Equal(OrdinaryRun, reading.Conflict(ActivityAdmission.BossTowerEntry, Current));
        Assert.Null(reading.Conflict(ActivityAdmission.PrivateStoreOpening, Current));
    }

    [Fact]
    public void An_action_without_a_row_is_a_program_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Reading(Current).Reading.Conflict((ActivityAdmission)(-1), Current));

    /// <summary>
    /// Nothing in the activity domain keeps state but the activity store: every other field holds the session
    /// directory, the reading, the store, the admission or a constant table, and every field but a captured
    /// constructor parameter is readonly.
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
        Assert.Contains(typeof(CharacterActivityReading), types);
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

    /// <summary>Writes <paramref name="kind"/> for <paramref name="session"/> under the key its owner uses.</summary>
    internal static void Hold(CharacterActivityStore store, CharacterActivity kind, SelectedSessionIdentity session)
    {
        if ((kind & CharacterActivityKeys.ByCharacter) is var byCharacter and not None)
            store.Hold(byCharacter, session.CharacterId, session, ActivityWrite.Immediate);
        if ((kind & CharacterActivityKeys.BySession) is var bySession and not None)
            store.Hold(bySession, session, ActivityWrite.Immediate);
    }

    private static void Drop(CharacterActivityStore store, CharacterActivity kind, SelectedSessionIdentity session)
    {
        if ((kind & CharacterActivityKeys.ByCharacter) is var byCharacter and not None)
            store.Drop(byCharacter, session.CharacterId, ActivityWrite.Immediate);
        if ((kind & CharacterActivityKeys.BySession) is var bySession and not None)
            store.Drop(bySession, session, ActivityWrite.Immediate);
    }

    /// <summary>
    /// The reading for which <paramref name="current"/> is the only selection, every session in the world, over a store
    /// the case writes as the owners would.
    /// </summary>
    private static (CharacterActivityReading Reading, CharacterActivityStore Store) Reading(SelectedSessionIdentity? current)
    {
        var sessions = Recording.Of<ISelectedSessionDomainService>((method, args) => (method.Name, args[0]) switch
        {
            (nameof(ISelectedSessionDomainService.Find), AccountId account) => current is not null && current.AccountId == account ? current : null,
            (nameof(ISelectedSessionDomainService.IsInWorld), SelectedSessionIdentity) => true,
            _ => throw new NotSupportedException(method.Name),
        });
        var store = new CharacterActivityStore(TestRequired.TransactionScope(), sessions);
        return (new(sessions, store), store);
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
