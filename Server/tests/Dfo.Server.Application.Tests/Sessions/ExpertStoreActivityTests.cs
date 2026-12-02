using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Xunit;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// An expert store is written to the activity store by its owner when it opens and when it closes, by both keys its
/// judgements ask: the exact owner session and the character, whichever session of it holds the store.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ExpertStoreActivityTests
{
    private const CharacterActivity Kinds = CharacterActivity.ExpertStoreOfSession | CharacterActivity.ExpertStoreOfCharacter;

    private static readonly SelectedSessionIdentity Owner =
        new(new AccountId(1), new CharacterId(1), new("expert-1"), 1, 1, 10011);

    [Fact]
    public void A_store_holds_its_owner_by_both_keys_from_opening_until_it_closes()
    {
        var world = new World();
        TestGameplay.Run(() =>
        {
            world.AssertHeld(Owner, CharacterActivity.None);

            world.Open(Owner);
            world.AssertHeld(Owner, Kinds);

            Assert.NotNull(world.Stores.CloseOwned(Owner));
            world.AssertHeld(Owner, CharacterActivity.None);
        });
    }

    [Fact]
    public async Task A_store_staged_to_close_lets_go_of_its_owner_only_when_the_transaction_commits()
    {
        var world = new World();
        await TestGameplay.RunAsync(async () =>
        {
            world.Open(Owner);
            await using (world.Scope.Begin())
            {
                Assert.NotNull(world.Stores.StageCloseOwned(Owner));
                world.AssertHeld(Owner, Kinds);
            }
            world.AssertHeld(Owner, Kinds);

            await using (var transaction = world.Scope.Begin())
            {
                Assert.NotNull(world.Stores.StageCloseOwned(Owner));
                await transaction.CommitAsync(CancellationToken.None);
            }
            world.AssertHeld(Owner, CharacterActivity.None);
        });
    }

    /// <summary>
    /// A store recorded under another session of the character (<see cref="ExpertStoreDomainService.TryOpen"/> does not
    /// check the session) holds the character, not the current selection.
    /// </summary>
    [Fact]
    public void A_store_held_under_another_session_of_the_character_holds_it_by_character_alone()
    {
        var world = new World();
        var other = Owner with { ConnectionGeneration = Owner.ConnectionGeneration + 1 };
        TestGameplay.Run(() =>
        {
            world.Open(other);
            world.AssertHeld(Owner, CharacterActivity.ExpertStoreOfCharacter);
            Assert.Equal(Kinds, world.Activities.Read(other, Kinds));

            // Closing as the current selection finds no store of its own and leaves the other session's.
            Assert.Null(world.Stores.CloseOwned(Owner));
            world.AssertHeld(Owner, CharacterActivity.ExpertStoreOfCharacter);

            Assert.NotNull(world.Stores.CloseOwned(other));
            world.AssertHeld(Owner, CharacterActivity.None);
            Assert.Equal(CharacterActivity.None, world.Activities.Read(other, Kinds));
        });
    }

    private sealed class World
    {
        public World()
        {
            Scope = TestRequired.TransactionScope();
            // Owner is its account's current selection, whichever session of the character holds a store.
            var sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, args) =>
                method.Name == nameof(ISelectedSessionDomainService.Find) && args?[0] is AccountId account && account == Owner.AccountId
                    ? Owner
                    : null);
            Activities = new CharacterActivityStore(Scope, sessions);
            Stores = new ExpertStoreDomainService(Scope, Activities);
            Reading = new CharacterActivityReading(sessions, Activities);
        }

        public DomainTransactionScope Scope { get; }
        public CharacterActivityStore Activities { get; }
        public ExpertStoreDomainService Stores { get; }
        public CharacterActivityReading Reading { get; }

        public void Open(SelectedSessionIdentity owner) =>
            Assert.NotNull(Stores.TryOpen(owner, new TownAreaKey(1, 1, 0), new(ExpertStoreKind.DisjointMachine, [], 0, 100, 200, 0)));

        /// <summary>
        /// The owner's own queries by both keys, the reading and the store by character all answer
        /// <paramref name="expected"/> for <paramref name="session"/>.
        /// </summary>
        public void AssertHeld(SelectedSessionIdentity session, CharacterActivity expected)
        {
            Assert.Equal(expected, (Stores.HasOpenStore(session) ? CharacterActivity.ExpertStoreOfSession : CharacterActivity.None)
                | (Stores.HasOpenStore(session.CharacterId) ? CharacterActivity.ExpertStoreOfCharacter : CharacterActivity.None));
            Assert.Equal(expected, Reading.Read(session, Kinds));
            Assert.Equal(expected & CharacterActivity.ExpertStoreOfCharacter,
                Activities.ReadCharacter(session.CharacterId, CharacterActivity.ExpertStoreOfCharacter));
        }
    }
}
