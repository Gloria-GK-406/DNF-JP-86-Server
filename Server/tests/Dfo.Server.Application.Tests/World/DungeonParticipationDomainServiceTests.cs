using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.World;

public sealed class DungeonParticipationDomainServiceTests
{
    [Fact]
    public async Task Prepared_claim_excludes_an_interleaved_transaction_before_commit_or_rollback()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var accessor = new Accessor(); var service = new DungeonParticipationDomainService(accessor, new(accessor, TestSessions.Directory()));
            var boss = new DungeonParticipationOwner(DungeonParticipationMode.BossTower, Guid.NewGuid());
            var ordinary = new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, Guid.NewGuid());
            var first = new DomainTransaction(); accessor.Current = first;
            Assert.True(service.TryClaim([new(1)], boss));
            var barrier = first.Enlist(new object(), () => new Barrier());
            var firstCommit = first.CommitAsync(default).AsTask();
            await barrier.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var second = new DomainTransaction(); accessor.Current = second;
            Assert.True(service.TryClaim([new(1)], ordinary));
            await Assert.ThrowsAsync<InvalidOperationException>(() => second.CommitAsync(default).AsTask());
            barrier.Release.SetResult(); await firstCommit;
            accessor.Current = null; Assert.Equal(boss, service.Find(new(1)));
            var release = new DomainTransaction(); accessor.Current = release;
            service.Release(new(1), boss); await release.RollbackAsync();
            accessor.Current = null; Assert.Equal(boss, service.Find(new(1)));
            service.ReleaseCommitted(new(1), ordinary); Assert.Equal(boss, service.Find(new(1)));
            service.ReleaseCommitted(new(1), boss); Assert.Null(service.Find(new(1)));
        });
    }
    [Fact]
    public async Task An_aborted_prepared_claim_releases_its_reservation()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var accessor = new Accessor(); var service = new DungeonParticipationDomainService(accessor, new(accessor, TestSessions.Directory()));
            var owner = new DungeonParticipationOwner(DungeonParticipationMode.BossTower, Guid.NewGuid());
            var first = new DomainTransaction(); accessor.Current = first; Assert.True(service.TryClaim([new(1)], owner));
            first.Enlist(new object(), () => new FailedPrepare());
            await Assert.ThrowsAsync<InvalidOperationException>(() => first.CommitAsync(default).AsTask());
            var second = new DomainTransaction(); accessor.Current = second; Assert.True(service.TryClaim([new(1)], owner));
            await second.CommitAsync(default); accessor.Current = null; Assert.Equal(owner, service.Find(new(1)));
        });
    }
    [Fact]
    [Trait("Category", "Unit")]
    public async Task A_claim_and_a_release_reach_the_activity_store_with_their_transaction_and_a_committed_release_at_once()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var accessor = new Accessor(); var activities = new CharacterActivityStore(accessor, TestSessions.Directory());
            var service = new DungeonParticipationDomainService(accessor, activities);
            var ordinary = new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, Guid.NewGuid());
            var illusion = new DungeonParticipationOwner(DungeonParticipationMode.IllusionTower, Guid.NewGuid());
            var boss = new DungeonParticipationOwner(DungeonParticipationMode.BossTower, Guid.NewGuid());
            CharacterActivity Held() => activities.ReadCharacter(new(1), CharacterActivity.Dungeon);

            var rolledBack = new DomainTransaction(); accessor.Current = rolledBack;
            Assert.True(service.TryClaim([new(1)], illusion));
            Assert.Equal(CharacterActivity.IllusionTowerDungeon, Held());
            await rolledBack.RollbackAsync(); accessor.Current = null;
            Assert.Equal(CharacterActivity.None, Held());

            var claim = new DomainTransaction(); accessor.Current = claim;
            Assert.True(service.TryClaim([new(1)], illusion));
            await claim.CommitAsync(default); accessor.Current = null;
            Assert.Equal(CharacterActivity.IllusionTowerDungeon, Held());

            // A release and a claim of another mode in one transaction leave only the new mode's kind.
            var change = new DomainTransaction(); accessor.Current = change;
            service.Release(new(1), illusion);
            Assert.Equal(CharacterActivity.None, Held());
            Assert.True(service.TryClaim([new(1)], boss));
            await change.CommitAsync(default); accessor.Current = null;
            Assert.Equal(CharacterActivity.BossTowerDungeon, Held());

            var release = new DomainTransaction(); accessor.Current = release;
            service.Release(new(1), boss);
            await release.CommitAsync(default); accessor.Current = null;
            Assert.Equal(CharacterActivity.None, Held());

            var again = new DomainTransaction(); accessor.Current = again;
            Assert.True(service.TryClaim([new(1)], ordinary));
            await again.CommitAsync(default); accessor.Current = null;
            service.ReleaseCommitted(new(1), boss);
            Assert.Equal(CharacterActivity.OrdinaryDungeon, Held());
            service.ReleaseCommitted(new(1), ordinary);
            Assert.Equal(CharacterActivity.None, Held());
        });
    }

    /// <summary>
    /// A party entering again claims the new run in its entry transaction and ends the earlier run when that transaction
    /// commits, releasing the earlier claim at once: whichever commits first, the new claim is left in the owner and the
    /// store alike, because a committed release only removes the claim it names.
    /// </summary>
    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_committed_release_of_the_earlier_claim_during_the_new_claims_commit_leaves_the_new_claim_in_both(bool releaseFirst)
    {
        await TestGameplay.RunAsync(async () =>
        {
            var accessor = new Accessor(); var activities = new CharacterActivityStore(accessor, TestSessions.Directory());
            var service = new DungeonParticipationDomainService(accessor, activities);
            var earlier = new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, Guid.NewGuid());
            var next = new DungeonParticipationOwner(DungeonParticipationMode.Ordinary, Guid.NewGuid());
            var claim = new DomainTransaction(); accessor.Current = claim;
            Assert.True(service.TryClaim([new(1)], earlier));
            await claim.CommitAsync(default);

            var entry = new DomainTransaction(); accessor.Current = entry;
            var ending = new OnCommit(() => service.ReleaseCommitted(new(1), earlier));
            if (releaseFirst) entry.Enlist(ending, () => ending);
            Assert.True(service.TryClaim([new(1)], next));
            if (!releaseFirst) entry.Enlist(ending, () => ending);
            await entry.CommitAsync(default); accessor.Current = null;

            Assert.Equal(next, service.Find(new(1)));
            Assert.Equal(CharacterActivity.OrdinaryDungeon, activities.ReadCharacter(new(1), CharacterActivity.Dungeon));
        });
    }

    private sealed class Accessor : IDomainTransactionAccessor { public IDomainTransaction? Current { get; set; } }
    private sealed class OnCommit(Action apply) : ITransactionParticipant
    {
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask CommitAsync(CancellationToken ct) { apply(); return ValueTask.CompletedTask; }
        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }
    private sealed class Barrier : ITransactionParticipant
    {
        public bool CommitCanFail => true;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ValueTask PrepareAsync(CancellationToken ct) => ValueTask.CompletedTask;
        public async ValueTask CommitAsync(CancellationToken ct) { Entered.SetResult(); await Release.Task; }
        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }
    private sealed class FailedPrepare : ITransactionParticipant
    {
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken ct) => throw new InvalidOperationException("fail after claim preparation");
        public ValueTask CommitAsync(CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }
}
