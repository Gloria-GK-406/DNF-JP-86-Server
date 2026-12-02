using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Characterization of the dungeon-family admission points (spec-005 TASK-01): each test pins today's refusal, or
/// today's lack of one, at one judgement point named by its P number in the spec-005 admission recheck, and the
/// asymmetry it carries, numbered as in the recheck's section 4 (A3 the expert store asked by character or by session, A4 the
/// private store asked by almost no one, A5 the spellings of "in a dungeon", A11 each point's own refusal code or slot).
/// </summary>
/// <remarks>
/// Occupancy is set up only through the owners' own writes: a bare participation claim
/// (<see cref="IDungeonParticipationDomainService.TryClaim"/>), the real run store's entry, and the real towers'
/// entry. A bare claim is the only way to hold a participation with no run and no tower seat; it separates what a
/// point reads from the participation from what it reads off the run or the seat. These tests assert refusals only,
/// never frames.
/// </remarks>
public sealed partial class DungeonAdmissionCharacterizationTests
{
    private const int BossTicket = 2749110, IllusionTicket = 4183, IllusionTower = 11001;

    // ---- P1 DungeonAdmissionDomainService.PrepareAsync ---------------------------------------------------------

    [Fact]
    public async Task P1_a_participation_alone_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.NotNull((await Admit(f, Entry(f), Plain)).Batch);
            await Claim(f, DungeonParticipationMode.Ordinary);

            var refusal = (await Admit(f, Entry(f), Plain)).Refusal;

            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, refusal?.Failure);
            Assert.Equal((byte)2, refusal?.BlockedSlot);
        });
    }

    [Fact]
    public async Task P1_an_illusion_tower_seat_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Null((await EnterIllusion(f)).Rejection);

            var refusal = (await Admit(f, Entry(f), Plain)).Refusal;

            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, refusal?.Failure);
            Assert.Equal((byte)2, refusal?.BlockedSlot);
        });
    }

    [Fact]
    public async Task P1_a_mirror_entry_with_an_ordinary_run_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var mirror = Plain with { MirrorCatalog = new(1, 1, 99, 99, 0, 1, 1, new(1, 0, 0), [], []) };
            // Without a run the mirror entry gets past occupancy and stops at its entry position.
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Admit(f, Entry(f), mirror)).Refusal?.Failure);
            await BeginRun(f);

            var refusal = (await Admit(f, Entry(f), mirror)).Refusal;

            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, refusal?.Failure);
            Assert.Equal((byte)2, refusal?.BlockedSlot);
        });
    }

    /// <summary>
    /// P1, A5: the Anton raid map change is the one exemption that compares run identity; it lets the sortie's own
    /// members through although their participation stands.
    /// </summary>
    [Fact]
    public async Task P1_the_anton_raid_transfer_from_the_members_own_raid_run_is_exempt_and_nothing_else_is()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var raid = await BeginRun(f, new DungeonRunMode.AntonRaid(new(Guid.NewGuid(), 1, 0, 1, 0)));
            var raidChannel = Entry(f) with { IsRaidChannel = true };

            Assert.Null((await Admit(f, raidChannel, Plain with { RaidTransferFrom = raid.RunId })).Refusal);

            var outsideRaidChannel = (await Admit(f, Entry(f), Plain with { RaidTransferFrom = raid.RunId })).Refusal;
            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, outsideRaidChannel?.Failure);
            Assert.Equal((byte)2, outsideRaidChannel?.BlockedSlot);
            var otherSortie = (await Admit(f, raidChannel, Plain with { RaidTransferFrom = DungeonRunId.New() })).Refusal;
            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, otherSortie?.Failure);
            Assert.Equal((byte)2, otherSortie?.BlockedSlot);
        });
    }

    [Fact]
    public async Task P1_the_transfer_exemption_does_not_cover_a_run_that_is_not_an_anton_raid()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var ordinary = await BeginRun(f);

            var refusal = (await Admit(f, Entry(f) with { IsRaidChannel = true }, Plain with { RaidTransferFrom = ordinary.RunId })).Refusal;

            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, refusal?.Failure);
            Assert.Equal((byte)2, refusal?.BlockedSlot);
        });
    }

    // ---- P2 IllusionTowerDomainService.EnterAsync ----------------------------------------------------------------
    // Already pinned elsewhere: the own seat (IllusionTowerDomainServiceTests.Duplicate_and_stale_sessions_do_not_charge_again)
    // and this transaction's ordinary reservation (Ordinary_and_tower_entry_are_exclusive_even_inside_one_transaction with
    // ordinaryFirst, Rolled_back_ordinary_reservation_does_not_block_later_tower_entry). P2 answers without a slot.

    [Fact]
    public async Task P2_a_participation_alone_refuses_the_illusion_tower_without_a_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await Claim(f, DungeonParticipationMode.Ordinary);

            var refused = await EnterIllusion(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Null(refused.BlockedSlot);
            Assert.Equal(2, f.Count(IllusionTicket));
        });
    }

    [Fact]
    public async Task P2_an_ordinary_run_refuses_the_illusion_tower_without_a_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await BeginRun(f);

            var refused = await EnterIllusion(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Null(refused.BlockedSlot);
        });
    }

    [Fact]
    public async Task P2_a_boss_tower_seat_refuses_the_illusion_tower_without_a_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Null((await EnterBoss(f)).Rejection);

            var refused = await EnterIllusion(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Null(refused.BlockedSlot);
        });
    }

    // ---- P3 IllusionTowerDomainService.TryReserveOrdinaryEntry ---------------------------------------------------
    // The ordinary visit maps a false answer to DungeonEntryFailure.AlreadyInDungeon without a slot
    // (DungeonVisitDomainService.EnterPreparedCoreAsync); through a whole entry P1 refuses first, so the owner's own
    // answer is what can be pinned here.

    [Fact]
    public async Task P3_an_illusion_tower_seat_refuses_the_ordinary_reservation()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Null((await EnterIllusion(f)).Rejection);

            Assert.False(await Reserve(f));
        });
    }

    [Theory]
    [InlineData(DungeonParticipationMode.BossTower)]
    [InlineData(DungeonParticipationMode.IllusionTower)]
    public async Task P3_a_tower_participation_refuses_the_ordinary_reservation(DungeonParticipationMode mode)
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await Claim(f, mode);

            Assert.False(await Reserve(f));
        });
    }

    /// <summary>P3, A5: an ordinary participation is not refused here; ordinary replaces ordinary.</summary>
    [Fact]
    public async Task P3_an_ordinary_participation_does_not_refuse_the_ordinary_reservation()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await BeginRun(f);

            Assert.True(await Reserve(f));
        });
    }

    // ---- P4 BossTowerDomainService.EnterAsync --------------------------------------------------------------------
    // P4 refuses with the member's slot; when it passes, P1 runs next (BossTowerDomainService.EnterAsync).

    [Fact]
    public async Task P4_the_own_boss_tower_seat_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Null((await EnterBoss(f)).Rejection);

            var refused = await EnterBoss(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Equal((byte)1, refused.BlockedSlot);
            Assert.Equal(2, f.Count(BossTicket));
        });
    }

    [Fact]
    public async Task P4_an_ordinary_run_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await BeginRun(f);

            var refused = await EnterBoss(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Equal((byte)1, refused.BlockedSlot);
            Assert.Equal(3, f.Count(BossTicket));
        });
    }

    [Fact]
    public async Task P4_a_participation_alone_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await Claim(f, DungeonParticipationMode.Ordinary);

            var refused = await EnterBoss(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Equal((byte)1, refused.BlockedSlot);
        });
    }

    [Fact]
    public async Task P4_an_illusion_tower_seat_refuses_with_the_members_slot()
    {
        using var f = await Fixture();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Assert.Null((await EnterIllusion(f)).Rejection);

            var refused = await EnterBoss(f);

            Assert.Equal("AlreadyInDungeon", refused.Rejection);
            Assert.Equal((byte)1, refused.BlockedSlot);
        });
    }

    // ---- P24 ItemUseEffectDomainService (summoning an APC) -------------------------------------------------------
    // The real boss tower seat is pinned by BossTowerDomainServiceTests.Apc_doll_is_refused_without_consumption_but_ordinary_consumable_still_works.

    /// <summary>P24, A5: only the boss tower kind of participation refuses an APC summon; the mode is all that is read.</summary>
    [Theory]
    [InlineData(DungeonParticipationMode.BossTower, true)]
    [InlineData(DungeonParticipationMode.IllusionTower, false)]
    [InlineData(DungeonParticipationMode.Ordinary, false)]
    public async Task P24_only_a_boss_tower_participation_refuses_an_apc_summon(DungeonParticipationMode mode, bool refused)
    {
        using var f = await Fixture(s => s.AddSingleton<IItemUseRuleDefinitionSource>(new ApcRules()));
        await f.Seed(66, ApcRules.Apc, 2);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await Claim(f, mode);
            var effect = f.Services.GetRequiredService<IItemUseEffectDomainService>();
            var bag = f.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
                .GetStore(f.Session.CharacterId, BusinessInventoryStoreKind.Item).GetContainer(BusinessInventorySpace.Consumable);

            await using var tx = Scope(f).Begin();
            var used = await TestEffectFootprints.Run(f.Session, async footprint => await effect.UseAsync(f.Session,
                new(BusinessInventorySpace.Consumable, 1), (await bag.GetAsync(1, default))!, footprint, default));

            if (refused) Assert.Equal(ItemUsability.PlaceNotAllowed, used.Status);
            else Assert.NotEqual(ItemUsability.PlaceNotAllowed, used.Status);
        });
    }

    // ---- fixture ---------------------------------------------------------------------------------------------------

    /// <summary>The boss tower fixture with the illusion tower's synthetic rules beside it, at level 65 with tickets for both.</summary>
    private static async Task<ShopFixture> Fixture(Action<IServiceCollection>? configure = null)
    {
        var boss = new BossTowerDomainServiceTests.Rules();
        var f = BossTowerDomainServiceTests.Fixture(boss, configure: s =>
        {
            s.AddSingleton<IIllusionTowerRuleService>(new IllusionTowerDomainServiceTests.Rules());
            s.AddSingleton<IDungeonAdmissionRuleService>(new BossOnlyAdmission(boss));
            configure?.Invoke(s);
        });
        f.SetLevel(65);
        await f.Seed(65, BossTicket, 3);
        await f.Seed(67, IllusionTicket, 2);
        return f;
    }

    /// <summary>The boss tower's admission content for its own dungeon; any other dungeon has none, so P1 reads occupancy only.</summary>
    private sealed class BossOnlyAdmission(BossTowerDomainServiceTests.Rules boss) : IDungeonAdmissionRuleService
    {
        public ValueTask<DungeonAdmissionDefinition?> GetAsync(int dungeonId, CancellationToken ct) =>
            dungeonId == 3505 ? boss.GetAsync(dungeonId, ct) : ValueTask.FromResult<DungeonAdmissionDefinition?>(null);
        public ValueTask<IReadOnlySet<int>> OrdinaryOpeningQuestsAsync(DungeonAdmissionDefinition definition, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class ApcRules : IItemUseRuleDefinitionSource
    {
        public const int Apc = 2000;
        public ValueTask<ItemUseRule?> GetAsync(int id, CancellationToken ct) => ValueTask.FromResult<ItemUseRule?>(new(true, 0, 0, 1,
            ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere)
            { StackableType = "[waste]", RootTags = [id == Apc ? "[summon apc]" : "[hp recovery]"], SummonsApc = id == Apc });
    }

    private static readonly DungeonAdmissionOptions Plain = new() { EnforceOrdinaryDifficulty = false, ConsumesFatigue = false };

    private static DungeonEntryContext Entry(ShopFixture f) =>
        new(10000, new(DungeonDifficulty.Normal, [], []), 0, 0, [new(f.Session.AccountId, f.Session.CharacterId, 2, true)]);

    private static DomainTransactionScope Scope(ShopFixture f) => (DomainTransactionScope)f.Services.GetRequiredService<IDomainTransactionAccessor>();

    /// <summary>P1 as an entry transaction asks it; nothing is charged and the transaction is left to roll back.</summary>
    private static async Task<DungeonAdmissionDecision> Admit(ShopFixture f, DungeonEntryContext context, DungeonAdmissionOptions options)
    {
        await using var tx = Scope(f).Begin();
        return await f.Services.GetRequiredService<IDungeonAdmissionDomainService>().PrepareAsync(context, options, default);
    }

    private static async Task<bool> Reserve(ShopFixture f)
    {
        await using var tx = Scope(f).Begin();
        return f.Services.GetRequiredService<IIllusionTowerDomainService>().TryReserveOrdinaryEntry([f.Session.CharacterId]);
    }

    /// <summary>A committed participation with no run and no tower seat behind it.</summary>
    internal static async Task<DungeonParticipationOwner> Claim(IServiceProvider services, Dfo.Server.Data.Characters.CharacterId character,
        DungeonParticipationMode mode)
    {
        var owner = new DungeonParticipationOwner(mode, Guid.NewGuid());
        var scope = (DomainTransactionScope)services.GetRequiredService<IDomainTransactionAccessor>();
        await using var tx = scope.Begin();
        Assert.True(services.GetRequiredService<IDungeonParticipationDomainService>().TryClaim([character], owner));
        await tx.CommitAsync(default);
        return owner;
    }

    private static Task<DungeonParticipationOwner> Claim(ShopFixture f, DungeonParticipationMode mode) => Claim(f.Services, f.Session.CharacterId, mode);

    /// <summary>
    /// A committed single-member run through the real run store, which claims the ordinary participation as entry does.
    /// The layout is a fixed one-room stand-in; no point under test reads it except for its mode.
    /// </summary>
    internal static async Task<DungeonRunState> BeginRun(IServiceProvider services, Dfo.Server.Data.Accounts.AccountId account,
        Dfo.Server.Data.Characters.CharacterId character, DungeonRunMode? mode = null)
    {
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(10000, 0, 1, 1, cell, cell, 60000, 1,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(60000) });
        if (mode is not null) layout = layout with { Mode = mode };
        var scope = (DomainTransactionScope)services.GetRequiredService<IDomainTransactionAccessor>();
        await using var tx = scope.Begin();
        var run = services.DungeonRuns().BeginParty([new(account, character, 0, true)], layout, DungeonDifficulty.Normal);
        await tx.CommitAsync(default);
        Assert.Equal(run.RunId, services.DungeonRuns().Find(character)?.RunId);
        return run;
    }

    private static Task<DungeonRunState> BeginRun(ShopFixture f, DungeonRunMode? mode = null) =>
        BeginRun(f.Services, f.Session.AccountId, f.Session.CharacterId, mode);

    private static async Task<TowerEntryResult> EnterIllusion(ShopFixture f) =>
        await UseCaseDungeons.Illusion(f.Services).EnterAsync([new(f.Session, 0)], f.Session, 42, default, IllusionTower);

    private static async Task<BossTowerEntryResult> EnterBoss(ShopFixture f) =>
        await UseCaseDungeons.Boss(f.Services).EnterAsync([new(f.Session, 1)], f.Session, 42, default);
}
