using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Characterization of the run-kind entry engines and the guardian altar (spec-005 TASK-01: P5, P27, P28) on the real
/// archive. A run here is a committed single-member run through the real run store, which claims the ordinary
/// participation as an entry does; the guardian selection window is opened by the altar itself.
/// </summary>
public sealed class DungeonRunKindAdmissionCharacterizationTests
{
    private static readonly CharacterId Character = new(71);

    // ---- P27 the run-kind engines' own run check, ahead of P1 ----------------------------------------------------
    // The engines ask only the run (A5) and refuse before admission runs, so their refusal carries no slot, where P1's
    // would carry the member's (A11). Every member here sits in slot 2 so the two are told apart. The guardian altar's
    // check is pinned with its selection window below; the giant dragon is the engine that answers with a slot.

    [SkippableTheory]
    [InlineData(4123, DungeonDifficulty.Tier2)]  // GoldSilverHornDomainService
    [InlineData(3557, DungeonDifficulty.Tier2)]  // SealedTreasureDomainService
    [InlineData(100, DungeonDifficulty.Normal)]  // SouthernDaleDomainService
    [InlineData(3900, DungeonDifficulty.Normal)] // HerasDungeonDomainService
    [InlineData(4000, DungeonDifficulty.Normal)] // LostLandDungeonDomainService
    [InlineData(120, (DungeonDifficulty)2)]      // TournamentDungeonDomainService
    [InlineData(11006, DungeonDifficulty.Normal)] // AltarDungeonEngine
    [InlineData(5006, DungeonDifficulty.Normal)] // DarkElfRuinsDomainService
    public async Task P27_a_run_kind_engine_refuses_an_ordinary_run_before_admission_without_a_slot(int dungeon, DungeonDifficulty difficulty)
    {
        await using var f = await Fixture(DarkElfOpenDay);
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, Character));

        var attempt = await DungeonEntryRouteDriver.EnterAsync(f.Services, Entry(dungeon, difficulty));

        Assert.True(attempt.Failure == DungeonEntryFailure.AlreadyInDungeon, $"{attempt.Failure}: {attempt.Detail}");
        Assert.Null(attempt.BlockedSlot);
    }

    /// <summary>P27, A11: the giant dragon refuses a member already in a run with that member's slot.</summary>
    [SkippableFact]
    public async Task P27_the_giant_dragon_refuses_an_ordinary_run_with_the_members_slot_even_for_a_rechallenge_of_an_unsettled_run()
    {
        await using var f = await Fixture(DarkElfOpenDay);
        TestGameplay.Run(f.Services, () => f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
            .Begin(f.Session, new CharacterPositionState(18, 0, 300, 230, 0), 100));
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, Character));

        var entry = Entry(3200, DungeonDifficulty.Adventure);
        var attempt = await DungeonEntryRouteDriver.EnterAsync(f.Services, entry);
        Assert.True(attempt.Failure == DungeonEntryFailure.AlreadyInDungeon, $"{attempt.Failure}: {attempt.Detail}");
        Assert.Equal((byte)2, attempt.BlockedSlot);

        var rechallenge = await DungeonEntryRouteDriver.EnterAsync(f.Services,
            entry with { Facts = entry.Facts with { Intent = DungeonEntryIntent.OrdinaryRechallenge(3200) } });
        Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, rechallenge.Failure);
        Assert.Equal((byte)2, rechallenge.BlockedSlot);
    }

    // ---- P5 GuardianAltarDomainService.OpenAsync -----------------------------------------------------------------

    [SkippableFact]
    public async Task P5_an_ordinary_run_refuses_opening_the_guardian_altar()
    {
        await using var f = await GuardianFixture();
        Assert.NotNull(await Open(f));
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, Character));

        Assert.Null(await Open(f));
    }

    [SkippableFact]
    public async Task P5_a_participation_alone_refuses_opening_the_guardian_altar()
    {
        await using var f = await GuardianFixture();
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.Claim(f.Services, Character, DungeonParticipationMode.Ordinary));

        Assert.Null(await Open(f));
    }

    /// <summary>
    /// P5, A3: the expert store is asked by character, so a store recorded under another session of the same character
    /// refuses as well. <see cref="IExpertStoreDomainService.TryOpen"/> does not check the session, which is how such a
    /// store is set up here.
    /// </summary>
    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P5_an_expert_store_of_the_character_refuses_opening_the_guardian_altar(bool underAnotherSession)
    {
        await using var f = await GuardianFixture();
        var owner = underAnotherSession ? f.Session with { ConnectionGeneration = f.Session.ConnectionGeneration + 1 } : f.Session;
        TestGameplay.Run(f.Services, () => Assert.NotNull(f.Services.GetRequiredService<IExpertStoreDomainService>().TryOpen(owner,
            new TownAreaKey(1, 0, 0), new(ExpertStoreKind.DisjointMachine, [], 0, 100, 200, 0))));

        Assert.Null(await Open(f));
    }

    /// <summary>P5, A4: the private store (stall) is not asked; a character with a stall open still opens the altar.</summary>
    [SkippableFact]
    public async Task P5_a_private_store_does_not_refuse_opening_the_guardian_altar()
    {
        await using var f = await GuardianFixture();
        f.Sql($"INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,{(int)PremiumServiceType.PrivateStoreLicense},5000000000)");
        var stores = f.Services.GetRequiredService<IPrivateStoreDomainService>();
        await InGameplay(f, async () =>
        {
            await using var tx = f.Scope.Begin();
            await stores.OpenAsync(f.Session, new(0, 0, 0, 100, 200), null, default);
            await tx.CommitAsync(default);
            return true;
        });
        Assert.NotNull(f.Services.GetRequiredService<IPrivateStoreQueryDomainService>().Find(Character));

        Assert.NotNull(await Open(f));
    }

    // ---- P27 guardian altar and P28: inside the selection window -------------------------------------------------

    [SkippableFact]
    public async Task P27_the_guardian_altar_refuses_an_ordinary_run_inside_its_selection_window_without_a_slot()
    {
        await using var f = await GuardianFixture();
        Assert.NotNull(await Open(f));
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, Character));
        var altar = f.Services.GetRequiredService<IGuardianAltarDomainService>();
        Assert.True(TestGameplay.Run(f.Services, () => altar.IsSelecting(f.Session)));

        var attempt = await DungeonEntryRouteDriver.EnterAsync(f.Services, Entry(3511, DungeonDifficulty.Normal));

        Assert.True(attempt.Failure == DungeonEntryFailure.AlreadyInDungeon, $"{attempt.Failure}: {attempt.Detail}");
        Assert.Null(attempt.BlockedSlot);
    }

    [SkippableFact]
    public async Task P28_an_ordinary_run_inside_the_selection_window_refuses_every_progress_change()
    {
        await using var f = await GuardianFixture();
        var altar = f.Services.GetRequiredService<IGuardianAltarDomainService>();
        Assert.NotNull(await Open(f));
        // Without a run the window lets the star reset through (rolled back here).
        Assert.NotNull(await InGameplay(f, async () =>
        {
            await using var tx = f.Scope.Begin();
            return await altar.ResetStarsAsync(f.Session, default);
        }));
        await InGameplay(f, () => DungeonAdmissionCharacterizationTests.BeginRun(f.Services, f.Session.AccountId, Character));

        await InGameplay(f, async () =>
        {
            await using var tx = f.Scope.Begin();
            Assert.True(altar.IsSelecting(f.Session));
            Assert.Null(await altar.ResetStarsAsync(f.Session, default));
            Assert.Null(await altar.SetSlotAsync(f.Session, 0, GuardianAltarShopKind.Unit, 2000, default));
            Assert.Null(await altar.ExchangeSlotsAsync(f.Session, 0, 1, 0, 0, default));
            Assert.Null(await altar.BuyAsync(f.Session, GuardianAltarShopKind.Unit, 2000, 1, 1, default));
            Assert.Null(await altar.ClaimAchievementAsync(f.Session, 1, default));
            return true;
        });
    }

    // ---- fixture ---------------------------------------------------------------------------------------------------

    /// <summary>A Monday the dark elf ruins open on (DarkElfRuinsTests); the other engines check the run before any calendar.</summary>
    private static readonly DateTimeOffset DarkElfOpenDay = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8));

    /// <summary>The time GuardianAltarLifecycleTests open the altar at.</summary>
    private static readonly DateTimeOffset GuardianDay = new(2026, 10, 27, 8, 0, 0, TimeSpan.Zero);

    private sealed class Clock(DateTimeOffset at) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => at;
    }

    private static async Task<LearningFixture> Fixture(DateTimeOffset at)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var f = new LearningFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(new Clock(at));
        });
        await f.SeedAsync();
        return f;
    }

    /// <summary>The guardian altar fixture of GuardianAltarLifecycleTests.</summary>
    private static async Task<LearningFixture> GuardianFixture()
    {
        var f = await Fixture(GuardianDay);
        f.Sql("INSERT INTO character_stats(character_id,carried_gold) VALUES(71,1000000)");
        TestGameplay.Run(f.Services, () => f.Services.GetRequiredService<ICharacterContainerDomainService>().Register(Character,
            new PersistentItemContainer(ContainerId.ForCharacter(Character, InventoryContainerType.Main), new(InventoryContainerType.Main, 0),
                f.Services.GetRequiredService<IItemDomainStore>(), f.Scope,
                f.Services.GetRequiredService<IItemPlacementRuleService>(), f.Services.GetRequiredService<IItemSlotRuleService>())));
        return f;
    }

    private static DungeonEntryContext Entry(int dungeon, DungeonDifficulty difficulty) =>
        new(dungeon, DungeonEntryFacts.None with { Difficulty = difficulty }, 0, 0, [new(new(1), Character, 2, true)]);

    /// <summary>Opens the altar's selection window in a committed transaction, as the opening command does.</summary>
    private static Task<GuardianAltarProgress?> Open(LearningFixture f) => InGameplay(f, async () =>
    {
        await using var tx = f.Scope.Begin();
        var opened = await f.Services.GetRequiredService<IGuardianAltarDomainService>().OpenAsync(f.Session, default);
        await tx.CommitAsync(default);
        return opened;
    });

    private static Task<T> InGameplay<T>(LearningFixture f, Func<Task<T>> body) => TestGameplay.RunAsync(f.Services, body);
}
