using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Rental;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.World;

public sealed class HellDungeonEntryTests
{
    private const int FriendshipCoinItemId = 490000707;

    [Fact]
    public async Task Friendship_hell_refuses_short_party_then_settles_and_returns_a_spendable_coin()
    {
        await using var f = FriendshipFixture();
        await f.SeedAsync();
        var second = f.EnterWorld(2, 72, "friendship-peer");
        TestGameplay.Run(f.Services, () => TestParties.Form(f.Services.GetRequiredService<IPartyService>(), Party));
        await ChangeFriendship(f, "configure", 0);
        await ChangeFriendship(f, "enable", 1);
        await SeedTicket(f, new(71), FriendshipCoinItemId, 4, 0);
        await SeedTicket(f, new(72), 3330, 9, 0);

        var refused = await DungeonEntryRouteDriver.EnterAsync(f.Services, Context());
        Assert.Equal(DungeonEntryFailure.MissingHellTicket, refused.Failure);
        Assert.Equal((byte)1, refused.BlockedSlot);
        Assert.Equal(4, await Count(f, new(71), FriendshipCoinItemId));
        Assert.Equal(9, await Count(f, new(72), 3330));
        Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        Assert.Null(f.Services.DungeonRuns().Find(new CharacterId(71)));

        await SeedTicket(f, new(72), 3330, 1, 1);
        var entered = await DungeonEntryRouteDriver.EnterAsync(f.Services, Context());
        Assert.True(Assert.IsType<DungeonRunMode.Hell>(entered.Entry!.Layout.Mode).Plan.FriendshipParty);
        Assert.Equal(0, await Count(f, new(71), FriendshipCoinItemId));
        Assert.Equal(0, await Count(f, new(72), 3330));
        Assert.Equal(1, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        await ChangeFriendship(f, "disable", 2);

        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var runs = f.Services.DungeonRuns();
            var run = runs.Find(new CharacterId(71))!;
            var plan = Assert.IsType<DungeonRunMode.Hell>(run.Layout.Mode).Plan;
            var enemy = new DungeonCellActorState(1, new DungeonRoomActor(1000, 80, 3),
                true, false, [], false) { IsHellTemplate = true, HellGroupIndex = 11 };
            var seed = new DungeonCellSeed(plan.Cell, plan.MapId, 1, [enemy], []) { HellGroups = [new(11, [1], [])] };
            var moved = Assert.IsType<DungeonRunState>(runs.TryMove(new(71), run.RunId, run.RoomVersion, plan.Cell, seed));
            var death = runs.TryClaimActorDeath(new(71), 1)!;
            Assert.True(runs.CommitActorDeath(death)!.HellPartyDefeated);
            Assert.Null(runs.TryClaimActorDeath(new(71), 1));
            Assert.NotNull(runs.TryOpenClear(new(71), run.RunId, moved.RoomVersion));

            var settlements = f.Services.GetRequiredService<IDungeonClearSettlementDomainService>();
            var mailbox = TestUseCase.Mailbox(f.Services);
            var failed = runs.TryClaimSettlement(f.Session.CharacterId, run.RunId)!;
            Assert.NotNull(failed);
            await using (var tx = f.Scope.Begin())
                await Grant(f.Session);
            Assert.Empty(await mailbox.InboxAsync(f.Session.CharacterId));
            Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM domain_events WHERE event_type='dungeon.clear-settled'"));
            Assert.True(runs.ReleaseSettlement(failed));

            foreach (var session in new[] { f.Session, second })
            {
                var claim = runs.TryClaimSettlement(session.CharacterId, run.RunId)!;
                Assert.NotNull(claim);
                await TestUseCase.RunAsync(f.Services, () => Grant(session));
                Assert.NotNull(runs.CommitSettlement(claim));
                Assert.Null(runs.TryClaimSettlement(session.CharacterId, run.RunId));
            }

            // One fact per paid settlement, with the run's facts fixed at settlement.
            Assert.Equal(2, f.Scalar("SELECT COUNT(*) FROM domain_events WHERE event_type='dungeon.clear-settled'"));
            foreach (var member in Party)
                Assert.Equal(1, f.Scalar($"""
                    SELECT COUNT(*) FROM domain_events WHERE event_type='dungeon.clear-settled'
                    AND json_extract(payload_json,'$.Character.Value')={member.CharacterId.Value}
                    AND json_extract(payload_json,'$.Kind')={(int)DungeonRunKind.Hell}
                    AND json_extract(payload_json,'$.SettlementLevel')=85 AND json_extract(payload_json,'$.ClientRankPoint')=99
                    AND json_extract(payload_json,'$.Participated')=1 AND json_extract(payload_json,'$.Awarded')=1
                    AND json_extract(payload_json,'$.HellPartyDefeated')=1 AND json_extract(payload_json,'$.PartySize')=2
                    """));

            foreach (var member in Party)
            {
                var attachment = Assert.Single(Assert.Single(await mailbox.InboxAsync(member.CharacterId)).Attachments);
                Assert.Equal(new MailAsset.Stackable(FriendshipCoinItemId, 1), attachment.Asset);
                await mailbox.ClaimAsync(member.CharacterId, attachment.Id);
                Assert.Equal(1, await Count(f, member.CharacterId, FriendshipCoinItemId));
            }

            ValueTask<ClearExperienceResult> Grant(SelectedSessionIdentity session) =>
                TestEffectFootprints.Run(session, footprint => settlements.GrantAsync(
                    session.AccountId, session.CharacterId, run.Layout.DungeonId,
                    new(5, 0, 1, 99, 1, 2, 85), session, run.RunId.Value, 85, null, footprint, default));
        });
    }

    [Theory]
    [InlineData(false, true, 1, 0, 0, true, 0, 0)]
    [InlineData(true, false, 1, 8, 20, true, 0, 20)]
    [InlineData(true, false, 1, 7, 20, true, 7, 0)]
    [InlineData(true, false, 1, 7, 0, false, 7, 0)]
    [InlineData(true, true, 2, 4, 10, true, 4, 10)]
    [InlineData(false, false, 2, 4, 10, false, 4, 10)]
    public async Task Friendship_prices_respect_schedule_party_size_and_pass_priority(
        bool open, bool hasPass, int members, int coins, int invitations, bool enters, int coinsLeft, int invitationsLeft)
    {
        await using var f = FriendshipFixture();
        await f.SeedAsync();
        if (open)
        {
            await ChangeFriendship(f, "configure", 0);
            await ChangeFriendship(f, "enable", 1);
        }
        var roster = Party.Take(members).ToArray();
        if (members > 1)
            TestGameplay.Run(f.Services, () => TestParties.Form(f.Services.GetRequiredService<IPartyService>(), roster));
        foreach (var member in roster)
        {
            TestGameplay.Run(f.Services, () => Register(f, member.CharacterId));
            if (hasPass) await SeedTicket(f, member.CharacterId, 4444, 1, 0);
            if (coins > 0) await SeedTicket(f, member.CharacterId, FriendshipCoinItemId, coins, 1);
            if (invitations > 0) await SeedTicket(f, member.CharacterId, 3330, invitations, 2);
        }

        var result = await DungeonEntryRouteDriver.EnterAsync(f.Services, Context() with { Participants = roster });
        Assert.Equal(enters, result.Entry is not null);
        if (enters) Assert.Equal(open && members > 1, Assert.IsType<DungeonRunMode.Hell>(result.Entry!.Layout.Mode).Plan.FriendshipParty);
        foreach (var member in roster)
        {
            Assert.Equal(0, await Count(f, member.CharacterId, 4444));
            Assert.Equal(coinsLeft, await Count(f, member.CharacterId, FriendshipCoinItemId));
            Assert.Equal(invitationsLeft, await Count(f, member.CharacterId, 3330));
        }
    }

    private static LearningFixture FriendshipFixture() => new(configure: services =>
    {
        new Dfo.Server.Protocol.ProtocolModule().ConfigureServices(services,
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var structures = new Structures();
        services.AddSingleton<IItemPlacementDefinitionSource>(new Placements());
        services.AddSingleton<IDungeonStructureRuleService>(structures);
        services.AddSingleton<IDungeonAdmissionRuleService>(structures);
        services.AddSingleton<IDungeonDifficultyRuleService>(new TestDungeonDifficultyRules());
        services.AddSingleton<IHellDungeonDefinitionSource>(new Content());
        services.AddSingleton<IDespairTowerContentSource>(new NoDespairFloors());
        services.AddSingleton<IDungeonRoomActorSource>(new RoomActors());
        services.AddSingleton<IDungeonCellFactory>(new Cells());
        services.AddSingleton(TestRequired.DisabledEpicPieceShop);
        services.AddSingleton(TestRequired.Absent<IAccountLuckyStarDomainService>((method, _) =>
            method.Name == nameof(IAccountLuckyStarDomainService.GrantForClearAsync)
                ? ValueTask.FromResult(new LuckyStarMutation(default, 0))
                : null));
        services.AddSingleton(TestRequired.Absent<IGuildContributionDomainService>((method, _) =>
            method.Name == nameof(IGuildContributionDomainService.AwardClearAsync)
                ? ValueTask.FromResult<ItemDeliveryReceipt?>(null)
                : null));
        services.AddSingleton(TestRequired.Absent<ICharacterExperienceAwardDomainService>((method, _) =>
            method.Name == nameof(ICharacterExperienceAwardDomainService.AwardAsync)
                ? ValueTask.FromResult<ExperienceAward?>(new(new(Base: 1), 85, 1, false))
                : null));
    });

    private static Task ChangeFriendship(LearningFixture f, string action, long revision) =>
        TestGameplay.RunAsync(f.Services, async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var id = FriendshipHellEvent.Definition.EventId;
            var change = action == "configure"
                ? new Dfo.Server.Data.Events.EventChange(id, revision, action, "友情深渊", "友情深渊",
                    "", "", "", now.AddHours(-1), now.AddHours(1), null)
                : new Dfo.Server.Data.Events.EventChange(id, revision, action);
            await TestUseCase.RunAsync(f.Services, () => f.Services.GetRequiredService<IEventManagementDomainService>()
                .ChangeAsync(change, "test", now, default));
        });

    [Theory]
    [InlineData("rules")]
    [InlineData("definition")]
    [InlineData("resolve")]
    [InlineData("prepare")]
    [InlineData("final-layout")]
    public async Task Invalid_hell_configuration_refuses_without_ticket_fatigue_or_run(string boundary)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 30, 0);
            var (hell, runs) = Service(f, failureBoundary: boundary);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default);
                Assert.Equal(DungeonEntryFailure.HellConfigurationInvalid, result.Failure);
                Assert.NotNull(result.Detail);
                Assert.Null(result.Entry);
                await tx.CommitAsync(default);
            }
            Assert.Equal(30, await Count(f, new(71), 3330));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
            Assert.Null(runs.Find(new CharacterId(71)));
        });
    }

    [Fact]
    public async Task InvalidData_from_hell_cell_creation_remains_an_exception()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 30, 0);
            var (hell, runs) = Service(f, failureBoundary: "cell");
            await using (var tx = f.Scope.Begin())
            {
                var error = await Assert.ThrowsAsync<InvalidDataException>(async () =>
                    await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default));
                Assert.Equal("unexpected hell cell failure", error.Message);
            }
            Assert.Equal(30, await Count(f, new(71), 3330));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
            Assert.Null(runs.Find(new CharacterId(71)));
        });
    }
    [Fact]
    public async Task Production_routing_algorithm_commits_manual_entry_and_ticket_debit_without_an_outer_transaction()
    {
        await using var f = new LearningFixture(configure: services =>
        {
            new Dfo.Server.Protocol.ProtocolModule().ConfigureServices(services,
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            services.AddSingleton<IItemPlacementDefinitionSource>(new Placements());
            services.AddSingleton<IDungeonStructureRuleService>(new Structures());
            services.AddSingleton<IDungeonAdmissionRuleService>(new Structures());
            services.AddSingleton<IDungeonDifficultyRuleService>(new Dfo.Server.Application.Tests.Support.TestDungeonDifficultyRules());
            services.AddSingleton<IHellDungeonDefinitionSource>(new Content());
            services.AddSingleton<IDespairTowerContentSource>(new NoDespairFloors());
            services.AddSingleton<IDungeonRoomActorSource>(new RoomActors());
            services.AddSingleton<IDungeonCellFactory>(new Cells());
        });
        await f.SeedAsync();
        await SeedTicket(f, new(71), 3330, 30, 0);
        var result = await DungeonEntryRouteDriver.EnterAsync(f.Services, Context() with { Participants = [Party[0]] });
        Assert.NotNull(result.Entry);
        TestGameplay.Run(f.Services, () =>
        {
            var run = f.Services.DungeonRuns().Find(new CharacterId(71));
            Assert.NotNull(run);
            Assert.IsType<DungeonRunMode.Hell>(run.Layout.Mode);
        });
        Assert.Equal(10, await Count(f, new(71), 3330));
        Assert.Equal(1, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        Assert.Null(f.Scope.Current);
    }
    [Theory]
    [InlineData(0, 0, DungeonEntryKind.Normal)]
    [InlineData(1, 0, DungeonEntryKind.ManualHell)]
    [InlineData(0, 1, DungeonEntryKind.Normal)]
    [InlineData(3, 0, DungeonEntryKind.Normal)]
    [InlineData(4, 0, DungeonEntryKind.Normal)]
    public void Non_random_dungeon_only_routes_explicit_hell_mode(byte mode, byte practice, DungeonEntryKind expected) =>
        Assert.Equal(expected, new DungeonEntryDecisionDomainService(RuleService(new Content())).ResolveEntryKind(
            new(150, DungeonEntryFacts.None, mode, practice, Party)));

    [Theory]
    [InlineData(0, 0, 2, DungeonEntryKind.RandomHell)]
    [InlineData(0, 1, 2, DungeonEntryKind.Normal)]
    [InlineData(0, 0, 1, DungeonEntryKind.Normal)]
    [InlineData(1, 0, 2, DungeonEntryKind.ManualHell)]
    [Trait("Category", "Unit")]
    public void Supported_dungeon_only_considers_random_hell_for_ordinary_party_entry(
        byte mode, byte practice, int members, DungeonEntryKind expected) =>
        Assert.Equal(expected, new DungeonEntryDecisionDomainService(RuleService(new Content())).ResolveEntryKind(
            new(73, DungeonEntryFacts.None, mode, practice, Party.Take(members).ToArray())));

    [Theory]
    [InlineData(62.99, 0)]
    [InlineData(63, 63)]
    [InlineData(80.99, 80)]
    [InlineData(100, 100)]
    [Trait("Category", "Unit")]
    public void Random_hell_uses_the_whole_interest_value_only_after_threshold(double interest, int chance) =>
        Assert.Equal(chance, RuleService(new Content()).RandomEntryChance((decimal)interest));

    [Theory]
    [InlineData(63, true)]
    [InlineData(64, false)]
    [Trait("Category", "Unit")]
    public async Task The_rule_service_rolls_from_the_seed_at_the_percentage_boundary(int draw, bool hits)
    {
        var seed = Enumerable.Range(0, 1000).First(value => new Random(value).Next(1, 101) == draw);
        var ruleService = RuleService(new Content());
        var hit = await ruleService.RollRandomEntryAsync(73, new(73, "test", 70, true, [], 76),
            ruleService.RandomEntryChance(63m), seed, default);

        Assert.Equal(hits, hit is not null);
    }

    [Theory]
    [InlineData(62, 76, false, false, DungeonRunKind.Ordinary)]
    [InlineData(100, 69, false, false, DungeonRunKind.Ordinary)]
    [InlineData(100, 76, true, false, DungeonRunKind.Ordinary)]
    [InlineData(100, 76, false, true, null)]
    [InlineData(100, 76, false, false, DungeonRunKind.Hell)]
    public async Task Random_hell_preserves_ordinary_admission_and_resets_only_after_a_committed_hit(
        int initialInterest, byte basis, bool invalidHellLayout, bool missingOrdinaryMaterial, DungeonRunKind? expected)
    {
        await using var f = new LearningFixture(configure: services =>
        {
            new Dfo.Server.Protocol.ProtocolModule().ConfigureServices(services,
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            var structures = new Structures(
                missingOrdinaryMaterial ? [new(3330, 1, true)] : null,
                invalidHellLayout ? "final-layout" : null, basis);
            services.AddSingleton<IItemPlacementDefinitionSource>(new Placements());
            services.AddSingleton<IDungeonStructureRuleService>(structures);
            services.AddSingleton<IDungeonAdmissionRuleService>(structures);
            services.AddSingleton<IDungeonDifficultyRuleService>(new TestDungeonDifficultyRules());
            services.AddSingleton<IHellDungeonDefinitionSource>(new Content());
            services.AddSingleton<IDespairTowerContentSource>(new NoDespairFloors());
            services.AddSingleton<IDungeonRoomActorSource>(new RoomActors());
            services.AddSingleton<IDungeonCellFactory>(new Cells());
        });
        await f.SeedAsync();
        var interest = f.Services.GetRequiredService<IPartyHellInterestDomainService>();
        var key = TestGameplay.Run(f.Services, () =>
        {
            var realParty = TestParties.Form(f.Services.GetRequiredService<IPartyService>(), Party);
            Assert.Equal(1m, interest.Read(realParty));
            Assert.Equal(initialInterest, interest.Add(realParty, initialInterest - 1));
            if (missingOrdinaryMaterial)
                foreach (var member in Party)
                    Register(f, member.CharacterId);
            return realParty;
        });

        var context = Context() with { DungeonId = 73, RequestMode = 0 };
        if (expected == DungeonRunKind.Hell)
        {
            await TestGameplay.RunAsync(f.Services, async () =>
            {
                await using var transaction = f.Scope.Begin();
                var trial = await f.Services.GetRequiredService<IHellDungeonEntryDomainService>()
                    .EnterRandomAsync(context, default);
                Assert.NotNull(trial.Entry);
                Assert.Equal(100m, interest.Read(key));
            });
            Assert.Equal(100m, interest.Read(key));
        }

        var result = await DungeonEntryRouteDriver.EnterAsync(f.Services, context);
        Assert.Equal(expected, result.Entry?.Layout.Mode.Kind);
        Assert.Equal(expected == DungeonRunKind.Hell ? 1m : initialInterest, interest.Read(key));
        foreach (var member in Party)
            Assert.Equal(expected is null ? 0 : 1,
                (await Fatigue(f).BalanceOfAsync(member.CharacterId, default)).Used);
        if (missingOrdinaryMaterial)
            Assert.Equal(DungeonEntryFailure.MissingRequiredItem, result.Failure);
    }

    [Theory]
    [InlineData(45, 10)]
    [InlineData(70, 20)]
    [InlineData(85, 26)]
    [Trait("Category", "Unit")]
    public void Ticket_cost_scales_by_minimum_level_and_passes_have_priority(byte level, int count)
    {
        var rules = RuleService(new Content());
        Assert.Equal([new(4444, 1), new HellTicketAlternative(3330, count)],
            rules.TicketAlternatives(Rules, level, friendshipOpen: false, hasMultipleAccounts: true));
        Assert.Empty(rules.TicketAlternatives(Rules, 44, friendshipOpen: true, hasMultipleAccounts: true));
    }

    [Theory]
    [InlineData(false, 8, 21)]
    [InlineData(true, 4, 11)]
    [Trait("Category", "Unit")]
    public void Friendship_ticket_order_filters_content_and_rounds_odd_party_prices_up(
        bool hasMultipleAccounts, int coinCost, int invitationCost)
    {
        var rules = RuleService(new Content());
        var content = Rules with { FreePasses = [new(0, 1), new(4444, 2), new(5555, 0)], TicketIds = [0, 3330] };
        Assert.Equal([new(4444, 2), new(FriendshipCoinItemId, coinCost), new HellTicketAlternative(3330, invitationCost)],
            rules.TicketAlternatives(content, 73, true, hasMultipleAccounts));
        Assert.Empty(rules.TicketAlternatives(content with { FreePasses = [new(0, 1)], TicketIds = [0] },
            73, true, hasMultipleAccounts));
    }

    [Fact]
    public async Task Frozen_plan_uses_one_weighted_group_per_order_and_refuses_oversized_wire_rooms()
    {
        var content = new Content();
        var rules = RuleService(content);
        var plan = await rules.PrepareAsync(Rules, Layout, 42, default);
        Assert.NotNull(plan);
        Assert.Equal((byte)1, plan.Difficulty);
        Assert.Equal(new MazeCell(1, 0), plan.Cell);
        Assert.Equal(900, plan.MapId);
        Assert.Equal((byte)80, Assert.Single(plan.Actors).Actor.Level);
        Assert.Equal(plan.Actors, (await rules.PrepareAsync(Rules, Layout, 42, default))!.Actors);
        content.Actors = Enumerable.Repeat(new DungeonRoomActor(1000, 0, 0), 256).ToArray();
        Assert.Null(await rules.PrepareAsync(Rules, Layout, 42, default));
    }

    [SkippableTheory]
    [InlineData(72)]
    [InlineData(77)]
    public async Task Real_PVF_preparation_selects_a_declared_timegate_room_without_request_difficulty_override(int dungeonId)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        var structures = new DungeonStructureRuleService(content.GetRequiredService<IDungeonDefinitionSource>(),
            content.GetRequiredService<IDungeonMapDefinitionSource>(), TestRequired.NoQuests);
        var rules = new HellDungeonEntryRuleService(content.GetRequiredService<IHellDungeonDefinitionSource>(),
            content.GetRequiredService<IDungeonRoomActorSource>(), TestRequired.Absent<IItemPlacementRuleService>());
        var declarations = (await rules.GetRulesAsync(dungeonId, default))!;
        for (var seed = 0; seed < 20; seed++)
        {
            var layout = (await structures.ResolveTopologyAsync(dungeonId, DungeonEntryFacts.None, seed, default))!;
            var plan = await rules.PrepareAsync(declarations, layout, seed, default);
            Assert.NotNull(plan);
            Assert.Contains(plan.Cell, layout.Cells.Keys);
            Assert.Equal(declarations.Rooms[layout.MazeIndex].MapId, plan.MapId);
            Assert.NotEmpty(plan.Actors);
            Assert.All(plan.Actors, x => Assert.InRange(x.Actor.Level, (byte)1, byte.MaxValue));
            Assert.Equal(plan.Actors, (await rules.PrepareAsync(declarations, layout, seed, default))!.Actors);
            var frozen = await structures.PrepareLayoutAsync(
                layout with { Mode = new DungeonRunMode.Hell(plan) }, default);
            Assert.Equal(plan.MapId, (await structures.SelectMapAsync(frozen, null, plan.Cell, default)).MapId);
        }
    }

    [Theory]
    [InlineData(24, false)]
    [InlineData(30, true)]
    public async Task Ordinary_and_hell_costs_sharing_an_item_are_reserved_together_and_rebind_split_stacks(int total, bool success)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture(); await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 10, 0);
            await SeedTicket(f, new(71), 3330, total - 10, 1);
            var (hell, runs) = Service(f, required: [new(3330, 5, true)]);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default);
                if (success) Assert.NotNull(result.Entry);
                else Assert.Equal(DungeonEntryFailure.MissingHellTicket, result.Failure);
                await tx.CommitAsync(default);
            }
            Assert.Equal(success ? total - 25 : total, await Count(f, new(71), 3330));
            Assert.Equal(success, runs.Find(new CharacterId(71)) is not null);
        });
    }

    [Fact]
    public async Task Enough_hell_tickets_but_missing_a_different_ordinary_material_preserves_ordinary_refusal()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture(); await f.SeedAsync(); await SeedTicket(f, new(71), 3330, 30, 0);
            var (hell, runs) = Service(f, required: [new(5555, 1, true)]);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default);
                Assert.Equal(DungeonEntryFailure.MissingRequiredItem, result.Failure);
                Assert.Equal((byte)0, result.BlockedSlot);
                await tx.CommitAsync(default);
            }
            Assert.Equal(30, await Count(f, new(71), 3330)); Assert.Null(runs.Find(new CharacterId(71)));
        });
    }

    [Theory]
    [InlineData(3330, DungeonEntryFailure.MissingHellTicket)]
    [InlineData(5555, DungeonEntryFailure.MissingRequiredItem)]
    public async Task Payment_recheck_preserves_which_kind_of_material_became_insufficient(int removedItem, DungeonEntryFailure expected)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture(); await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 30, 0); await SeedTicket(f, new(71), 5555, 1, 1);
            var admission = new DungeonAdmissionDomainService(f.Services.GetRequiredService<ICharacterDungeonDifficultyDomainService>(), new DungeonDifficultyRuleService(TestRequired.NoDungeonAdmissions), Fatigue(f),
                f.Services.GetRequiredService<IDungeonEntryMaterialsDomainService>(), transactions: f.Scope, quests: TestRequired.Absent<Dfo.Server.Abstractions.Quests.ICharacterQuestLogDomainService>(), quotas: TestRequired.Absent<Dfo.Server.Abstractions.UsageQuotas.IUsageQuotaDomainService>(), events: TestRequired.Absent<Dfo.Server.Abstractions.DomainEvents.IEventService>(), sessions: TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>(), onlineCharacters: TestRequired.Absent<Dfo.Server.Abstractions.Characters.IOnlineCharacterRuntimeDomainService>(), runs: TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonRunDomainService>(), admissionRules: TestRequired.AdmissionRulesFrom(new Structures([new(5555, 1, true)])), couples: new Dfo.Server.Application.World.CoupleDungeonRule(TestRequired.Absent<Dfo.Server.Application.Marriage.IMarriageRelations>()), characters: Dfo.Server.Application.Tests.Support.CurrentCharacterStub.Domain(new() { Progress = new(85, 0) }), activityReading: Dfo.Server.Testing.TestRequired.ActivityReading(TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>()));
            await using (var tx = f.Scope.Begin())
            {
                var prepared = await admission.PrepareAsync(Context() with { Participants = [Party[0]] },
                    new() { HellTickets = [new(3330, 20)] }, default);
                Assert.NotNull(prepared.Batch);
                var material = f.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>().GetStore(new(71), BusinessInventoryStoreKind.Item)
                    .GetContainer(BusinessInventorySpace.Material);
                await material.TakeAsync((await material.GetAllAsync(default)).Single(x => x.ItemId == removedItem), null, default);
                var result = await admission.ConsumeAsync(prepared.Batch, default);
                Assert.Equal(expected, result.Refusal!.Failure);
            }
            Assert.Equal(30, await Count(f, new(71), 3330)); Assert.Equal(1, await Count(f, new(71), 5555));
        });
    }

    [Fact]
    public async Task Any_member_missing_tickets_refuses_without_debit_or_run()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 20, 0);
            Register(f, new(72));
            var (hell, runs) = Service(f);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context(), default);
                Assert.Equal(DungeonEntryFailure.MissingHellTicket, result.Failure);
                Assert.Equal((byte)1, result.BlockedSlot);
                await tx.CommitAsync(default);
            }
            Assert.Equal(20, await Count(f, new(71), 3330));
            Assert.Null(runs.Find(new CharacterId(71)));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Successful_party_entry_uses_pass_first_and_debits_split_stacks_once(bool commit)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 4444, 1, 0);
            await SeedTicket(f, new(71), 3330, 30, 1);
            await SeedTicket(f, new(72), 3330, 7, 0);
            await SeedTicket(f, new(72), 3330, 20, 1);
            var (hell, runs) = Service(f);
            TestParties.EnsureEntryParty(runs, Party);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context(), default);
                Assert.NotNull(result.Entry);
                Assert.Equal(3, result.Entry.InventoryChanges.Count);
                Assert.Single(result.Entry.Visits.Values.Select(x => x.Run.RunId).Distinct());
                Assert.All(result.Entry.Visits.Values, x =>
                {
                    Assert.IsType<DungeonRunMode.Hell>(x.Run.Layout.Mode);
                    Assert.Same(result.Entry.Layout.Mode, x.Run.Layout.Mode);
                });
                Assert.Null(runs.Find(new CharacterId(71))); // publish only at commit
                if (commit) await tx.CommitAsync(default);
            }
            Assert.Equal(commit ? 0 : 1, await Count(f, new(71), 4444));
            Assert.Equal(30, await Count(f, new(71), 3330));
            Assert.Equal(commit ? 7 : 27, await Count(f, new(72), 3330));
            Assert.Equal(commit ? 1 : 0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
            Assert.Equal(commit ? 1 : 0, (await Fatigue(f).BalanceOfAsync(new(72), default)).Used);
            if (commit) Assert.Equal(runs.Find(new CharacterId(71))!.RunId, runs.Find(new CharacterId(72))!.RunId);
            else Assert.Null(runs.Find(new CharacterId(72)));
        });
    }

    [Fact]
    public async Task Missing_prerequisite_and_practice_mode_reject_without_spending()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 20, 0);
            var (hell, runs) = Service(f, Rules with { RequiredQuestIds = [4391] });
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default);
                Assert.Equal(DungeonEntryFailure.HellQuestNotCleared, result.Failure);
                Assert.Equal(DungeonEntryFailure.HellUnavailable,
                    (await hell.EnterManualAsync(Context() with { PracticeMode = 1 }, default)).Failure);
                await tx.CommitAsync(default);
            }
            Assert.Equal(20, await Count(f, new(71), 3330));
            Assert.Null(runs.Find(new CharacterId(71)));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_party_member_uses_live_cleared_quests_instead_of_leaders_entry_facts(bool everyoneCleared)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 20, 0);
            await SeedTicket(f, new(72), 3330, 20, 0);
            f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(71,4391,1);");
            if (everyoneCleared) f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(72,4391,1);");
            var (hell, runs) = Service(f, Rules with { RequiredQuestIds = [4391] });
            TestParties.EnsureEntryParty(runs, Party);
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Facts = new(0, [], [4391]) }, default);
                if (everyoneCleared) Assert.NotNull(result.Entry);
                else
                {
                    Assert.Equal(DungeonEntryFailure.HellQuestNotCleared, result.Failure);
                    Assert.Equal((byte)1, result.BlockedSlot);
                }
                await tx.CommitAsync(default);
            }
            Assert.Equal(everyoneCleared ? 0 : 20, await Count(f, new(71), 3330));
            Assert.Equal(everyoneCleared ? 0 : 20, await Count(f, new(72), 3330));
            Assert.Equal(everyoneCleared, runs.Find(new CharacterId(71)) is not null);
        });
    }

    [Fact]
    public async Task Database_ticket_write_failure_rolls_back_fatigue_and_staged_run_together()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 20, 0);
            var (hell, runs) = Service(f);
            f.Sql("CREATE TRIGGER fail_ticket BEFORE DELETE ON item_slots BEGIN SELECT RAISE(ABORT,'hell test failure'); END;");
            await using (var tx = f.Scope.Begin())
            {
                await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(async () =>
                    await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default));
            }
            Assert.Equal(20, await Count(f, new(71), 3330));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
            Assert.Null(runs.Find(new CharacterId(71)));
        });
    }

    [Fact]
    public async Task Frozen_hell_room_survives_move_and_revisit_without_a_second_ticket_debit()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 40, 0);
            var (hell, runs) = Service(f);
            await using (var tx = f.Scope.Begin())
            {
                Assert.NotNull((await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default)).Entry);
                await tx.CommitAsync(default);
            }
            var start = runs.Find(new CharacterId(71))!;
            var visits = Dfo.Server.Application.Tests.Support.DungeonVisitTestFactory.Create(new Structures(), runs, new Selection(), new Cells(),
                f.Services.GetRequiredService<ICharacterDungeonDifficultyDomainService>(), new DungeonDifficultyRuleService(TestRequired.NoDungeonAdmissions), Fatigue(f), materials: f.Services.GetRequiredService<IDungeonEntryMaterialsDomainService>(), transactions: f.Scope);
            await using (var tx = f.Scope.Begin())
            {
                var room = await visits.MoveAsync(new(71), start, ((DungeonRunMode.Hell)start.Layout.Mode).Plan.Cell, default);
                Assert.NotNull(room);
                Assert.Equal(900, room.Run.CurrentRoomMapId);
                Assert.Same(start.Layout.Mode, room.Run.Layout.Mode);
                await tx.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin())
            {
                Assert.NotNull(await visits.MoveAsync(new(71), runs.Find(new CharacterId(71))!, start.CurrentCell, default));
                await tx.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin())
            {
                var room = await visits.MoveAsync(new(71), runs.Find(new CharacterId(71))!, ((DungeonRunMode.Hell)start.Layout.Mode).Plan.Cell, default);
                Assert.NotNull(room);
                Assert.False(room.FirstEntry);
                Assert.Empty(room.Actors);
                Assert.Same(start.Layout.Mode, room.Run.Layout.Mode);
                await tx.CommitAsync(default);
            }
            Assert.Equal(20, await Count(f, new(71), 3330));
            Assert.Equal(2, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Disabled_or_invalid_room_configuration_rejects_without_debit(bool disabled)
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = Fixture();
            await f.SeedAsync();
            await SeedTicket(f, new(71), 3330, 20, 0);
            var (hell, runs) = Service(f, disabled ? Rules with { Enabled = false } : Rules with { Rooms = new Dictionary<int, HellRoomDefinition>() });
            await using (var tx = f.Scope.Begin())
            {
                var result = await hell.EnterManualAsync(Context() with { Participants = [Party[0]] }, default);
                Assert.Equal(disabled ? DungeonEntryFailure.HellUnavailable : DungeonEntryFailure.HellConfigurationInvalid, result.Failure);
                await tx.CommitAsync(default);
            }
            Assert.Equal(20, await Count(f, new(71), 3330));
            Assert.Null(runs.Find(new CharacterId(71)));
            Assert.Equal(0, (await Fatigue(f).BalanceOfAsync(new(71), default)).Used);
        });
    }

    private static readonly DungeonRunParticipant[] Party = [new(new(1), new(71), 0, true), new(new(2), new(72), 1, false)];
    private static readonly DungeonLayout Layout = new(150, 0, 2, 1, new(0, 0), new(1, 0), 800, 42,
        new Dictionary<MazeCell, DungeonCellDefinition> { [new(0, 0)] = DungeonCellDefinition.Fixed(800), [new(1, 0)] = DungeonCellDefinition.Fixed(801) }) { BasisLevel = 80 };
    private static readonly HellDungeonDefinition Rules = new(true, [], [new(4444, 1)], [3330],
        new Dictionary<int, HellRoomDefinition> { [0] = new(900, new(1, 0), [new(11, 100, 1)]) });
    private static DungeonEntryContext Context() => new(150, DungeonEntryFacts.None, 1, 0, Party);
    private static LearningFixture Fixture() => new(configure: services =>
    {
        services.AddSingleton<IItemPlacementDefinitionSource>(new Placements());
        services.AddSingleton<IDungeonDifficultyRuleService>(new Dfo.Server.Application.Tests.Support.TestDungeonDifficultyRules());
    });
    private static ICharacterFatigueDomainService Fatigue(LearningFixture f) => f.Services.GetRequiredService<ICharacterFatigueDomainService>();
    private static HellDungeonEntryRuleService RuleService(Content content) =>
        new(content, new RoomActors(), TestRequired.Absent<IItemPlacementRuleService>());

    private static (IHellDungeonEntryDomainService, IDungeonRunDomainService) Service(LearningFixture f, HellDungeonDefinition? rules = null, IReadOnlyList<DungeonRequiredItem>? required = null, string? failureBoundary = null)
    {
        var structures = new Structures(required, failureBoundary);
        var runs = TestParties.Runs(f.Scope);
        var admission = new DungeonAdmissionDomainService(f.Services.GetRequiredService<ICharacterDungeonDifficultyDomainService>(), new DungeonDifficultyRuleService(TestRequired.NoDungeonAdmissions), Fatigue(f),
            f.Services.GetRequiredService<IDungeonEntryMaterialsDomainService>(), f.Services.GetRequiredService<ICharacterDomainService>(),
            quests: f.Services.GetRequiredService<Dfo.Server.Abstractions.Quests.ICharacterQuestLogDomainService>(), transactions: f.Scope, quotas: TestRequired.Absent<Dfo.Server.Abstractions.UsageQuotas.IUsageQuotaDomainService>(), events: TestRequired.Absent<Dfo.Server.Abstractions.DomainEvents.IEventService>(), sessions: TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>(), onlineCharacters: TestRequired.Absent<Dfo.Server.Abstractions.Characters.IOnlineCharacterRuntimeDomainService>(), runs: TestRequired.Absent<Dfo.Server.Abstractions.World.IDungeonRunDomainService>(), admissionRules: TestRequired.AdmissionRulesFrom(structures), couples: new Dfo.Server.Application.World.CoupleDungeonRule(TestRequired.Absent<Dfo.Server.Application.Marriage.IMarriageRelations>()), activityReading: Dfo.Server.Testing.TestRequired.ActivityReading(TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService>()));
        var fatigue = Fatigue(f);
        var visits = new DungeonVisitDomainService(structures, runs, new Selection(), new Cells(failureBoundary), fatigue, admission, luckyCharacters: new Dfo.Server.Application.Tests.Support.DungeonVisitTestFactory.NoLuckyCharacters(), fatigueCosts: Dfo.Server.Application.Tests.Support.DungeonVisitTestFactory.WithoutFatigueBenefits(fatigue), clock: TimeProvider.System, logger: Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Application.World.DungeonVisitDomainService>.Instance, tower: TestRequired.Absent<Dfo.Server.Abstractions.World.IllusionTower.IIllusionTowerDomainService>(),
            ancientGate: DungeonVisitTestFactory.CreateAncientGateEntry(structures, f.Scope),
            captureMission: f.Services.GetRequiredService<ICaptureObjectMissionDomainService>(),
            placements: new([], TimeProvider.System));
        return (new HellDungeonEntryDomainService(new FaultingHellRules(RuleService(new Content { Rules = rules ?? Rules }), failureBoundary),
            structures, visits, admission, TestRequired.Absent<IDimensionDungeonDomainService>(),
            TestRequired.Absent<IPartyService>(), TestRequired.Absent<IPartyHellInterestDomainService>(), f.Scope,
            f.Services.GetRequiredService<IEventManagementDomainService>(), TimeProvider.System), runs);
    }

    private static void Register(LearningFixture f, CharacterId character)
    {
        var registry = f.Services.GetRequiredService<ICharacterContainerDomainService>();
        if (registry.FindContainer(character, InventoryContainerType.Main) is not null) return;
        registry.Register(character, new PersistentItemContainer(ContainerId.ForCharacter(character, InventoryContainerType.Main),
            new(InventoryContainerType.Main, 0), f.Services.GetRequiredService<IItemDomainStore>(), f.Scope,
            f.Services.GetRequiredService<IItemPlacementRuleService>(), f.Services.GetRequiredService<IItemSlotRuleService>()));
    }
    private static async Task SeedTicket(LearningFixture f, CharacterId character, int id, int count, int slot)
    {
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            Register(f, character);
            var material = f.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>().GetStore(character, BusinessInventoryStoreKind.Item).GetContainer(BusinessInventorySpace.Material);
            await using var tx = f.Scope.Begin();
            var item = await f.Services.GetRequiredService<IItemLifecycleDomainService>().CreateAsync(ItemSnapshot.FromCore(StackableItemCore.Create(3, id, count), true), default);
            await material.PutAsync(slot, item, default);
            await tx.CommitAsync(default);
        });
    }
    private static async Task<int> Count(LearningFixture f, CharacterId character, int id) =>
        (await f.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>().GetStore(character, BusinessInventoryStoreKind.Item)
            .GetContainer(BusinessInventorySpace.Material).GetAllAsync(default)).Where(x => x.ItemId == id).Sum(x => x.Count);
    private sealed class Placements : IItemPlacementDefinitionSource
    {
        public ValueTask<ItemPlacement?> GetAsync(int id, CancellationToken token) => ValueTask.FromResult<ItemPlacement?>(new(3, 1000, new(BusinessInventorySpace.Material, 0, 55)) { ItemId = id });
    }
    private sealed class NoDespairFloors : IDespairTowerContentSource
    {
        public DespairTowerCatalog Load() => new(70, 3, []);
    }
    private sealed class Content : IHellDungeonDefinitionSource
    {
        public HellDungeonDefinition Rules { get; init; } = HellDungeonEntryTests.Rules;
        public IReadOnlyList<DungeonRoomActor> Actors { get; set; } = [new(1000, 0, 0)];
        public ValueTask<HellDungeonDefinition?> GetAsync(int id, CancellationToken token) => ValueTask.FromResult<HellDungeonDefinition?>(Rules);
        public ValueTask<HellPartyDefinition> GetPartyAsync(CancellationToken token) => ValueTask.FromResult(new HellPartyDefinition([new(1, 100)], [new(11, 1, Actors)]));
    }
    private sealed class RoomActors : IDungeonRoomActorSource
    {
        public ValueTask<IReadOnlyList<DungeonRoomActor>> GetAsync(int map, CancellationToken token) => ValueTask.FromResult<IReadOnlyList<DungeonRoomActor>>([]);
    }
    private sealed class FaultingHellRules(IHellDungeonEntryRuleService inner, string? boundary) : IHellDungeonEntryRuleService
    {
        public bool CanConsiderRandomEntry(int dungeonId, byte requestMode, byte practiceMode, int participantCount) =>
            inner.CanConsiderRandomEntry(dungeonId, requestMode, practiceMode, participantCount);
        public int RandomEntryChance(decimal interest) => inner.RandomEntryChance(interest);
        public ValueTask<HellDungeonDefinition?> RollRandomEntryAsync(int dungeonId, DungeonDefinition? definition,
            int chance, int seed, CancellationToken cancellationToken) =>
            inner.RollRandomEntryAsync(dungeonId, definition, chance, seed, cancellationToken);
        public ValueTask<HellDungeonDefinition?> GetRulesAsync(int id, CancellationToken token) =>
            boundary == "rules" ? throw new InvalidDataException("invalid hell rules") : inner.GetRulesAsync(id, token);
        public ValueTask<HellEntryPlan?> PrepareAsync(HellDungeonDefinition rules, DungeonLayout layout, int seed, CancellationToken token) =>
            boundary == "prepare" ? throw new InvalidDataException("invalid hell plan") : inner.PrepareAsync(rules, layout, seed, token);
        public IReadOnlyList<HellTicketAlternative> TicketAlternatives(HellDungeonDefinition rules, byte level,
            bool friendshipOpen, bool hasMultipleAccounts) => inner.TicketAlternatives(rules, level, friendshipOpen, hasMultipleAccounts);
        public ValueTask<bool> HasUsableFriendshipCoinAsync(CancellationToken token) => inner.HasUsableFriendshipCoinAsync(token);
        public ItemDeliveryGrant? FriendshipClearReward(DungeonRunState run, AccountId account, CharacterId character) =>
            inner.FriendshipClearReward(run, account, character);
    }
    private sealed class Structures(IReadOnlyList<DungeonRequiredItem>? required = null, string? failureBoundary = null,
        byte basis = 80) : IDungeonStructureRuleService, IDungeonAdmissionRuleService
    {
        public async ValueTask<DungeonAdmissionDefinition?> GetAsync(int id, CancellationToken ct) =>
            await GetDefinitionAsync(id, ct) is { } definition ? DungeonAdmissionDefinition.From(definition) : null;
        public ValueTask<IReadOnlySet<int>> OrdinaryOpeningQuestsAsync(DungeonAdmissionDefinition definition, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask<DungeonDefinition?> GetDefinitionAsync(int id, CancellationToken token) => failureBoundary == "definition"
            ? throw new InvalidDataException("invalid test maze") : ValueTask.FromResult<DungeonDefinition?>(new(id, "test", 70, true, [], basis) { RequiredItems = required ?? [] });
        public ValueTask<DungeonLayout?> ResolveAsync(int id, DungeonEntryFacts facts, int seed, CancellationToken token) => failureBoundary == "resolve"
            ? throw new InvalidDataException("invalid test maze") : ValueTask.FromResult<DungeonLayout?>(Layout with { DungeonId = id, BasisLevel = basis });
        public ValueTask<DungeonLayout> PrepareLayoutAsync(DungeonLayout layout, CancellationToken token)
        {
            Assert.IsType<DungeonRunMode.Hell>(layout.Mode);
            return failureBoundary == "final-layout" ? throw new InvalidDataException("invalid final hell layout")
                : ValueTask.FromResult(layout);
        }
        public ValueTask<DungeonMapSelection> SelectMapAsync(DungeonLayout layout, MazeCell? from, MazeCell target, CancellationToken token) => ValueTask.FromResult(DungeonMapSelection.Selected(layout.Mode is DungeonRunMode.Hell { Plan: var hell } && hell.Cell == target ? hell.MapId : layout.Cells[target].MapCandidates[0]));
    }
    private sealed class Selection : IDungeonSelectionRuleService
    {
        public bool DefersSelectionState(byte level, bool tutorialCompleted = false) => false;
    }
    private sealed class Cells(string? failureBoundary = null) : IDungeonCellFactory
    {
        public ValueTask<DungeonCellSeed> CreateAsync(DungeonCellCreationContext context, CancellationToken token) => failureBoundary == "cell"
            ? throw new InvalidDataException("unexpected hell cell failure") : ValueTask.FromResult(DungeonCellSeed.CompleteEmpty(context.Cell, context.MapId));
    }
}
