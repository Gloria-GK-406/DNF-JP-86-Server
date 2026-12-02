using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Xunit;

namespace Dfo.Server.Application.Tests.PrivateStore;

/// <summary>
/// A stall is written to the activity store by its owner at every change to the stalls it keeps, under the session
/// that opened it, and counts there only while that session is in the world, as <see cref="Application.PrivateStore.PrivateStoreDomainService.Find"/> answers.
/// </summary>
public sealed partial class PrivateStoreVisitTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_stall_holds_its_seller_from_opening_until_it_is_withdrawn()
    {
        var world = new World();
        var owner = world.Join(Session(1));
        AssertStall(world, owner, held: false);

        await TestGameplay.RunAsync(async () => await world.Stores.OpenAsync(owner, new(0, 2, 2, 100, 200), null, default));
        AssertStall(world, owner, held: true);

        TestGameplay.Run(() => Assert.NotNull(world.Stores.Withdraw(owner)));
        AssertStall(world, owner, held: false);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_closed_stall_lets_go_of_its_seller_only_when_the_close_commits()
    {
        var world = new World();
        var owner = world.Join(Session(1));
        await TestGameplay.RunAsync(async () =>
        {
            await world.Stores.OpenAsync(owner, new(0, 2, 2, 100, 200), null, default);
            Assert.NotNull(await world.Stores.CloseAsync(owner, default));
        });
        AssertStall(world, owner, held: true);

        await world.Transaction.RollbackAsync();
        AssertStall(world, owner, held: true);

        world.Transaction = new();
        await TestGameplay.RunAsync(async () => Assert.NotNull(await world.Stores.CloseAsync(owner, default)));
        AssertStall(world, owner, held: true);
        await TestGameplay.RunAsync(async () => await world.Transaction.CommitAsync(default));
        AssertStall(world, owner, held: false);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_stall_counts_only_while_the_session_holding_it_is_in_the_world()
    {
        var world = new World();
        var owner = world.Join(Session(1));
        await TestGameplay.RunAsync(async () => await world.Stores.OpenAsync(owner, new(0, 2, 2, 100, 200), null, default));

        world.InWorld.Remove(owner);
        var again = world.Join(Session(1, generation: 2));
        AssertStall(world, again, held: false);

        // The later session opens over the stall the earlier one left behind, and holds it itself.
        await TestGameplay.RunAsync(async () => await world.Stores.OpenAsync(again, new(0, 2, 2, 100, 200), null, default));
        AssertStall(world, again, held: true);
        world.InWorld.Add(owner);
        world.InWorld.Remove(again);
        AssertStall(world, owner, held: false);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_stall_the_return_task_takes_down_lets_go_of_its_seller()
    {
        var world = new World();
        var owner = world.Join(Session(1));
        world.Goods.Lines[(owner.CharacterId, 0)] = new PrivateStoreLine(0, 100, new ItemSnapshot { ItemId = 3037, Count = 5, IsPile = true });
        await TestGameplay.RunAsync(async () => await world.Stores.OpenAsync(owner, new(0, 2, 2, 100, 200), null, default));
        world.InWorld.Remove(owner);

        Assert.Equal(1, await TestGameplay.RunAsync(() => world.Stores.ReturnAbandonedAsync(32, default).AsTask()));
        await TestGameplay.RunAsync(async () => await world.Transaction.CommitAsync(default));

        // Back in the world, the seller shows the entry is gone rather than hidden by its absence.
        world.InWorld.Add(owner);
        AssertStall(world, owner, held: false);
    }

    /// <summary>The owner and the activity store agree on whether <paramref name="session"/>'s character has a stall.</summary>
    private static void AssertStall(World world, SelectedSessionIdentity session, bool held)
    {
        var expected = held ? CharacterActivity.PrivateStall : CharacterActivity.None;
        Assert.Equal(held, world.Stores.Find(session.CharacterId) is not null);
        Assert.Equal(expected, world.Activities.ReadCharacter(session.CharacterId, CharacterActivity.PrivateStall));
        Assert.Equal(expected, world.Activities.Read(session, CharacterActivity.PrivateStall));
    }
}
