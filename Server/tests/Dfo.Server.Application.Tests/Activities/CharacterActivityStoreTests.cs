using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// The activity store on its own: staged and immediate writes, the two keys, the stall's holder in the world, and a
/// session's end; and the reading's check of a reader against it.
/// </summary>
[Trait("Category", "Unit")]
public sealed class CharacterActivityStoreTests
{
    private static readonly SelectedSessionIdentity Current = SelectedSessionIdentity.Create(new(1), new(1), new("store-1"), 2, 10011);
    private static readonly SelectedSessionIdentity Older = Current with { ConnectionGeneration = 1 };
    private static readonly CharacterActivity All = CharacterActivityReading.All;
    private static readonly SelectedSessionIdentity Other = SelectedSessionIdentity.Create(new(2), new(2), new("store-2"), 1, 10011);

    [Fact]
    public Task A_staged_entry_is_seen_in_its_transaction_and_after_commit_and_never_after_rollback() => TestGameplay.RunAsync(async () =>
    {
        var world = new World();

        var committed = world.Begin();
        world.Store.Hold(TradeAccepted, Current, ActivityWrite.Staged);
        world.Store.Hold(OrdinaryDungeon, Current.CharacterId, Current, ActivityWrite.Staged);
        Assert.Equal(TradeAccepted | OrdinaryDungeon, world.Store.Read(Current, All));
        Assert.Equal(OrdinaryDungeon, world.Store.ReadCharacter(Current.CharacterId, CharacterActivityKeys.ByCharacter));
        world.Accessor.Current = null;
        Assert.Equal(None, world.Store.Read(Current, All));
        world.Accessor.Current = committed;
        await committed.CommitAsync(default);
        world.Accessor.Current = null;
        Assert.Equal(TradeAccepted | OrdinaryDungeon, world.Store.Read(Current, All));

        var rolledBack = world.Begin();
        world.Store.Hold(StreetAssaultBattle, Current, ActivityWrite.Staged);
        world.Store.Drop(OrdinaryDungeon, Current.CharacterId, ActivityWrite.Staged);
        Assert.Equal(TradeAccepted | StreetAssaultBattle, world.Store.Read(Current, All));
        await rolledBack.RollbackAsync();
        world.Accessor.Current = null;
        Assert.Equal(TradeAccepted | OrdinaryDungeon, world.Store.Read(Current, All));
    });

    [Fact]
    public Task The_last_staged_write_of_a_transaction_is_the_one_that_commits() => TestGameplay.RunAsync(async () =>
    {
        var world = new World();

        var transaction = world.Begin();
        world.Store.Hold(TradeUnaccepted, Current, ActivityWrite.Staged);
        world.Store.Drop(TradeUnaccepted, Current, ActivityWrite.Staged);
        world.Store.Drop(DuelSeat, Current.CharacterId, ActivityWrite.Staged);
        world.Store.Hold(DuelSeat | PracticeDuelSeat, Current.CharacterId, Current, ActivityWrite.Staged);
        world.Store.Drop(PracticeDuelSeat, Current.CharacterId, ActivityWrite.Staged);
        Assert.Equal(DuelSeat, world.Store.Read(Current, All));
        await transaction.CommitAsync(default);
        world.Accessor.Current = null;

        Assert.Equal(DuelSeat, world.Store.Read(Current, All));
    });

    [Fact]
    public Task An_immediate_entry_is_seen_at_once_and_a_rollback_does_not_undo_it() => TestGameplay.RunAsync(async () =>
    {
        var world = new World();

        var transaction = world.Begin();
        world.Store.Hold(OrdinaryRun, Current.CharacterId, Current, ActivityWrite.Immediate);
        world.Store.Hold(ExpertStoreOfSession, Current, ActivityWrite.Immediate);
        Assert.Equal(OrdinaryRun | ExpertStoreOfSession, world.Store.Read(Current, All));
        world.Accessor.Current = null;
        Assert.Equal(OrdinaryRun | ExpertStoreOfSession, world.Store.Read(Current, All));
        world.Accessor.Current = transaction;
        await transaction.RollbackAsync();
        world.Accessor.Current = null;
        Assert.Equal(OrdinaryRun | ExpertStoreOfSession, world.Store.Read(Current, All));

        world.Store.Drop(OrdinaryRun, Current.CharacterId, ActivityWrite.Immediate);
        world.Store.Drop(ExpertStoreOfSession, Current, ActivityWrite.Immediate);
        Assert.Equal(None, world.Store.Read(Current, All));
    });

    [Fact]
    public void A_staged_write_needs_a_writable_transaction() => TestGameplay.Run(() =>
    {
        var world = new World();

        Assert.Throws<InvalidOperationException>(() => world.Store.Hold(TradeAccepted, Current, ActivityWrite.Staged));
        world.Accessor.Current = new DomainTransaction(readOnly: true);
        Assert.Throws<InvalidOperationException>(() => world.Store.Hold(OrdinaryRun, Current.CharacterId, Current, ActivityWrite.Staged));
        Assert.Throws<InvalidOperationException>(() => world.Store.Drop(OrdinaryRun, Current.CharacterId, ActivityWrite.Staged));
        world.Accessor.Current = null;
        Assert.Equal(None, world.Store.Read(Current, All));
    });

    [Fact]
    public void A_write_names_kinds_of_one_key_and_a_character_is_asked_only_kinds_keyed_by_character() => TestGameplay.Run(() =>
    {
        var world = new World();

        Assert.Throws<ArgumentException>(() => world.Store.Hold(None, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.Hold(None, Current.CharacterId, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.Hold(TradeAccepted | OrdinaryRun, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.Hold(TradeAccepted | OrdinaryRun, Current.CharacterId, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.Drop(OrdinaryRun, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.Drop(ExpertStoreOfSession, Current.CharacterId, ActivityWrite.Immediate));
        // The expert store keyed by character is the one kind whose key differs from its reader's.
        Assert.Throws<ArgumentException>(() => world.Store.Hold(ExpertStoreOfCharacter, Current, ActivityWrite.Immediate));
        Assert.Throws<ArgumentException>(() => world.Store.ReadCharacter(Current.CharacterId, OrdinaryRun | RaidRecruitment));
        Assert.Equal(None, world.Store.Read(Current, All));
    });

    [Fact]
    public void A_kind_keyed_by_session_answers_only_its_exact_holder() => TestGameplay.Run(() =>
    {
        var world = new World();

        world.Store.Hold(TradeUnaccepted | StreetAssaultInvitation | ExpertStoreOfSession | RaidRecruitment, Older, ActivityWrite.Immediate);

        Assert.Equal(TradeUnaccepted | StreetAssaultInvitation | ExpertStoreOfSession | RaidRecruitment, world.Store.Read(Older, All));
        Assert.Equal(None, world.Store.Read(Current, All));
        Assert.Equal(StreetAssaultInvitation, world.Store.Read(Older, StreetAssaultInvitation | OrdinaryRun));
    });

    [Fact]
    public void A_kind_keyed_by_character_answers_any_session_of_the_character_and_the_character() => TestGameplay.Run(() =>
    {
        var world = new World();

        world.Store.Hold(BossTowerDungeon | BossTowerSeat | ExpertStoreOfCharacter, Older.CharacterId, Older, ActivityWrite.Immediate);

        Assert.Equal(BossTowerDungeon | BossTowerSeat | ExpertStoreOfCharacter, world.Store.Read(Current, All));
        Assert.Equal(BossTowerDungeon | BossTowerSeat | ExpertStoreOfCharacter, world.Store.Read(Older, All));
        Assert.Equal(BossTowerSeat, world.Store.ReadCharacter(Current.CharacterId, BossTowerSeat | OrdinaryRun));
        Assert.Equal(None, world.Store.Read(Other, All));
        Assert.Equal(None, world.Store.ReadCharacter(Other.CharacterId, CharacterActivityKeys.ByCharacter));
    });

    [Fact]
    public void Without_a_holder_an_entry_is_held_by_the_characters_current_selection_if_any() => TestGameplay.Run(() =>
    {
        var world = new World();
        world.Selected[Current.CharacterId] = Current;

        world.Store.Hold(OrdinaryDungeon, Current.CharacterId, null, ActivityWrite.Immediate);
        world.Store.Hold(OrdinaryDungeon, Other.CharacterId, null, ActivityWrite.Immediate);
        Assert.Equal(OrdinaryDungeon, world.Store.Read(Current, All));
        Assert.Equal(OrdinaryDungeon, world.Store.Read(Other, All));

        world.Store.EndSession(Current);
        world.Store.EndSession(Other);

        // The first was held by the selection that ended; the second by none, so only its owner removes it.
        Assert.Equal(None, world.Store.Read(Current, All));
        Assert.Equal(OrdinaryDungeon, world.Store.Read(Other, All));
    });

    [Fact]
    public void A_private_stall_counts_only_while_its_holder_is_in_the_world() => TestGameplay.Run(() =>
    {
        var world = new World();

        world.Store.Hold(PrivateStall, Current.CharacterId, Current, ActivityWrite.Immediate);
        world.Store.Hold(PrivateStall, Other.CharacterId, null, ActivityWrite.Immediate);
        Assert.Equal(None, world.Store.Read(Current, All));
        Assert.Equal(None, world.Store.ReadCharacter(Current.CharacterId, PrivateStall));

        world.InWorld.Add(Current);
        Assert.Equal(PrivateStall, world.Store.Read(Current, All));
        Assert.Equal(PrivateStall, world.Store.Read(Older, All));
        Assert.Equal(PrivateStall, world.Store.ReadCharacter(Current.CharacterId, PrivateStall));
        // Held by no session, it is in no world.
        Assert.Equal(None, world.Store.Read(Other, All));
    });

    [Fact]
    public Task Ending_a_session_removes_every_entry_it_holds_and_nothing_else() => TestGameplay.RunAsync(async () =>
    {
        var world = new World();
        world.Store.Hold(TradeAccepted | RaidRecruitment, Current, ActivityWrite.Immediate);
        world.Store.Hold(TradeUnaccepted, Older, ActivityWrite.Immediate);
        world.Store.Hold(OrdinaryDungeon | DuelSeat, Current.CharacterId, Current, ActivityWrite.Immediate);
        world.Store.Hold(IllusionTowerSeat, Current.CharacterId, Older, ActivityWrite.Immediate);
        world.Store.Hold(OrdinaryRun, Current.CharacterId, null, ActivityWrite.Immediate);
        world.Store.Hold(StreetAssaultBattle, Other, ActivityWrite.Immediate);
        world.Store.Hold(BossTowerSeat, Other.CharacterId, Other, ActivityWrite.Immediate);

        // A departure runs in no transaction; one still open elsewhere keeps what it staged.
        var open = world.Begin();
        world.Store.Hold(StreetAssaultInvitation, Current, ActivityWrite.Staged);
        world.Accessor.Current = null;
        world.Store.EndSession(Current);

        Assert.Equal(IllusionTowerSeat | OrdinaryRun, world.Store.Read(Current, All));
        Assert.Equal(TradeUnaccepted | IllusionTowerSeat | OrdinaryRun, world.Store.Read(Older, All));
        Assert.Equal(StreetAssaultBattle | BossTowerSeat, world.Store.Read(Other, All));
        world.Accessor.Current = open;
        await open.CommitAsync(default);
        world.Accessor.Current = null;
        Assert.Equal(StreetAssaultInvitation | IllusionTowerSeat | OrdinaryRun, world.Store.Read(Current, All));
    });

    [Fact]
    public void A_write_off_the_executor_is_refused()
    {
        var world = new World();

        Assert.Throws<GameplayOffExecutorException>(() => world.Store.Hold(TradeAccepted, Current, ActivityWrite.Immediate));
        Assert.Throws<GameplayOffExecutorException>(() => world.Store.EndSession(Current));
        Assert.Equal(None, world.Store.Read(Current, All));
    }

    /// <summary>The reading's migration check: kinds outside the compared set are not looked at, a difference inside fails.</summary>
    [Fact]
    public void The_reading_fails_when_a_reader_and_the_store_disagree_on_a_compared_kind()
    {
        var seats = new DuelSeatActivityReader(TestRequired.Absent<Dfo.Server.Abstractions.Pvp.IPvpRoomQueryDomainService>());

        CharacterActivityReading.Agree(seats, Current, DuelSeat, DuelSeat | PracticeDuelSeat, DuelSeat);
        CharacterActivityReading.Agree(seats, Current, None, DuelSeat, None);
        var error = Assert.Throws<InvalidOperationException>(() =>
            CharacterActivityReading.Agree(seats, Current.CharacterId, DuelSeat | PracticeDuelSeat, DuelSeat | PracticeDuelSeat, DuelSeat));
        Assert.Contains(nameof(DuelSeatActivityReader), error.Message);
        Assert.Contains(nameof(PracticeDuelSeat), error.Message);
    }

    /// <summary>A store over a settable transaction and a session directory the case writes.</summary>
    private sealed class World
    {
        public World() => Store = new CharacterActivityStore(Accessor, CharacterActivityReadingTests.Recording.Of<ISelectedSessionDomainService>(
            (method, args) => method.Name switch
            {
                nameof(ISelectedSessionDomainService.FindByCharacter) => Selected.GetValueOrDefault((CharacterId)args[0]!),
                nameof(ISelectedSessionDomainService.IsInWorld) => InWorld.Contains((SelectedSessionIdentity)args[0]!),
                _ => throw new NotSupportedException(method.Name),
            }));

        public Accessor Accessor { get; } = new();

        public Dictionary<CharacterId, SelectedSessionIdentity> Selected { get; } = [];

        public HashSet<SelectedSessionIdentity> InWorld { get; } = [];

        public CharacterActivityStore Store { get; }

        public DomainTransaction Begin()
        {
            var transaction = new DomainTransaction();
            Accessor.Current = transaction;
            return transaction;
        }
    }

    private sealed class Accessor : IDomainTransactionAccessor
    {
        public IDomainTransaction? Current { get; set; }
    }
}
