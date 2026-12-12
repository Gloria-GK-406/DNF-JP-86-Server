using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class EpicRoadAdmissionTests
{
    [SkippableFact]
    public async Task Real_ticket_action_acknowledges_and_projects_five_bytes_without_spending_on_replay()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var fixture = new CeraShopFixture(useArchive: true);
        const int ticket = 490002303;
        await fixture.Host.Seed(69, ticket, 2);
        var services = fixture.Host.Services;
        var now = fixture.Host.Clock.GetUtcNow();
        await TestGameplay.RunAsync(services, async () =>
        {
            var management = services.GetRequiredService<IEventManagementDomainService>();
            var scope = services.GetRequiredService<DomainTransactionScope>();
            await using (var tx = scope.Begin())
            {
                await management.ChangeAsync(Configure(now), "test", now, default);
                await tx.CommitAsync(default);
            }
            await using (var tx = scope.Begin())
            {
                await management.ChangeAsync(new(286, 1, "enable"), "test", now, default);
                await tx.CommitAsync(default);
            }
        });
        var counter = new GameInboundFrameCounter();
        var (ordinal, fresh) = counter.Observe(1);
        var body = new byte[19];
        BinaryPrimitives.WriteInt16LittleEndian(body, 69);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(7), 255); // Fixture action; the client byte is pending capture.
        var metadata = new GameMessageMetadata(1, 0x0204, 0, 1)
            { InboundOrdinal = ordinal, SequenceIsFresh = fresh }.WithRawBody(body);
        var registration = services.GetServices<GameMessageDecoderRegistration>().Single(x => x.Type == 0x0204 && x.Selector == 1);
        var decoder = (IGameMessageDecoder)services.GetRequiredService(registration.DecoderType);
        var dispatcher = services.GetRequiredService<INetworkMessageDispatcher>();
        await dispatcher.DispatchAsync(new(fixture.Host.Connection), Assert.IsType<QuestClearCouponRequest>(decoder.Decode(metadata, body)), default);
        var response = Assert.Single(fixture.Host.Sender.Messages.OfType<QuestClearCouponResponse>());
        Assert.True(response.Succeeded);
        Assert.Equal(255u, response.Action);
        Assert.Contains(fixture.Host.Sender.Messages.Select(fixture.Encode), frame =>
            BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x049A
            && BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(frame.Length - 5)) == 6004 && frame[^1] == 11);
        var (replayed, replayFresh) = counter.Observe(1);
        await dispatcher.DispatchAsync(new(fixture.Host.Connection), Assert.IsType<QuestClearCouponRequest>(decoder.Decode(
            metadata with { InboundOrdinal = replayed, SequenceIsFresh = replayFresh }, body)), default);
        Assert.Equal(1, fixture.Host.Count(ticket));
        Assert.Equal((byte)11, await services.GetRequiredService<IEpicRoadAccessDomainService>()
            .RemainingAsync(fixture.Host.Session.AccountId, now, default));
    }

    [SkippableFact]
    public async Task Town_gate_entry_room_clear_and_account_allowance_share_one_activity()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock();
        await using var fixture = new LearningFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton<IIndependentDropRuleService>(provider =>
                new EpicRoadEpicDropFixture(ActivatorUtilities.CreateInstance<IndependentDropRuleService>(provider)));
        });
        await fixture.SeedAsync();
        var services = fixture.Services;
        services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        var table = services.GetRequiredService<IIndependentDropTableSource>().Load();
        foreach (var bossCode in new[] { 140019, 140020, 140021 })
        {
            var rows = table.Rows.Where(row => row.SourceType == (int)IndependentDropSourceType.Monster && row.SourceId == bossCode).ToArray();
            Assert.Equal(3, rows.Count(row => row.ItemId == 490003519 && row.Fields[3] == 1_000_000 && row.Fields[8] == 1));
            var epicPool = Assert.Single(rows, row => row.PoolMode == 1);
            Assert.Equal(100_000, epicPool.Fields[3]);
            Assert.Equal(1, epicPool.Fields[8]);
            Assert.Equal(235, epicPool.Choices.Length);
            Assert.All(epicPool.Choices, choice => Assert.True(table.Items[choice.ItemId] is
                { Kind: DropItemKind.Equipment, Rarity: DropRarity.Epic }, $"Unexpected template {choice.ItemId}"));
        }
        var session = fixture.Session;
        var domain = services.GetRequiredService<IEpicRoadAccessDomainService>();
        var management = services.GetRequiredService<IEventManagementDomainService>();
        var visits = services.GetRequiredService<IDungeonVisitDomainService>();
        var runs = services.DungeonRuns();
        var transit = services.GetRequiredService<ITownTransitDomainService>();
        var placement = services.GetRequiredService<IEntryPlacementRuleService>();
        var spawn = (await placement.ResolveAsync(new(1, 10010, Dfo.Server.Data.Channel.ChannelEntryKind.General), 21, default)).Spawn;
        var seria = new CharacterPositionState(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, 0);
        var entry = new DungeonEntryContext(6004, DungeonEntryFacts.None, 0, 0,
            [new(session.AccountId, session.CharacterId, 0, true)]);

        await TestGameplay.RunAsync(services, async () =>
        {
            var runtime = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
            runtime.Begin(session, seria, 100);
            services.GetRequiredService<ICharacterContainerDomainService>().Register(session.CharacterId,
                new PersistentItemContainer(ContainerId.ForCharacter(session.CharacterId, InventoryContainerType.Main),
                    new(InventoryContainerType.Main, 0), services.GetRequiredService<IItemDomainStore>(), fixture.Scope,
                    services.GetRequiredService<IItemPlacementRuleService>(), services.GetRequiredService<IItemSlotRuleService>()));
            Assert.Equal(TownCrossingRefusal.EpicRoadEntry,
                (await transit.RefuseCrossingAsync(session, seria, 28, 0, default))?.Reason);
            await InTransaction(() => management.ChangeAsync(Configure(clock.Now), "test", clock.Now, default));
            await InTransaction(async () => await management.ChangeAsync(new EventChange(286, 1, "enable"), "test", clock.Now, default));
            var nativeEvent = Assert.Single(await management.GetEventInfoListAsync(session.AccountId, clock.Now, default),
                x => x.EventId == 286);
            Assert.False(nativeEvent.HasDetail);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter()).Failure);
            Assert.Null(await transit.RefuseCrossingAsync(session, seria, 28, 0, default));
            var valley = new CharacterPositionState(28, 0, 300, 200, 0);
            Assert.Equal(seria, transit.StoredPositionAfter(seria, valley));
            Assert.Null(transit.StoredPositionAfter(valley, valley with { AreaId = 1 }));
            Assert.NotNull(await transit.CrossAsync(session, 1, valley.TownId, valley.AreaId, valley.X, valley.Y, true, default));
            Assert.Single(transit.LeaveTown([session], TownAreaDepartureReason.DungeonSelection));
            Assert.Equal((byte)10, await domain.RemainingAsync(session.AccountId, clock.Now, default));

            var accepted = await Enter();
            Assert.True(accepted.Entry is not null, accepted.ToString());
            Assert.True(Assert.IsType<DungeonRunMode.EpicRoad>(accepted.Entry.Layout.Mode).DropsEquipment);
            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await Enter()).Failure);
            Assert.Equal((byte)9, await domain.RemainingAsync(session.AccountId, clock.Now, default));
            Assert.Equal((byte)10, await domain.RemainingAsync(new(2), clock.Now, default));

            var run = runs.Find(session.CharacterId)!;
            while (!run.IsBossRoom)
            {
                foreach (var actor in run.CurrentCellState!.Actors.Where(x => x.BlocksClear && !x.IsDead))
                {
                    Assert.NotNull((await Kill(run, actor)).Death);
                    run = runs.Find(session.CharacterId)!;
                }
                var next = Assert.Single(run.Layout.Cells.Keys, cell =>
                    !run.VisitedCells.Contains(cell) && run.Layout.CanTraverse(run.CurrentCell, cell));
                var move = await InTransaction(() => visits.TryMoveAsync(session.CharacterId, run, next, default));
                Assert.True(move.Visit is not null, move.ToString());
                run = runs.Find(session.CharacterId)!;
            }

            var boss = Assert.Single(run.CurrentCellState!.Actors, x => x.BlocksClear);
            var death = await Kill(run, boss);
            var drops = death.Death!.Change!.AddedGroundItems;
            var coins = drops.Where(x => x.ItemId == 490003519).ToArray();
            Assert.Equal(3, coins.Sum(x => x.Count));
            var epic = Assert.Single(drops, x => x.Rarity == DropRarity.Epic);
            Assert.True(epic.IsEquipment);
            Assert.Null((await Kill(run, boss)).Death);
            var clear = services.GetRequiredService<IDungeonClearDomainService>();
            Assert.NotNull(await clear.TryOpenClearAsync(session.AccountId, session.CharacterId, run.RunId, run.RoomVersion, default));
            Assert.Null(await clear.TryOpenClearAsync(session.AccountId, session.CharacterId, run.RunId, run.RoomVersion, default));
            var pickup = services.GetRequiredService<IGroundPickupDomainService>();
            foreach (var coin in coins)
            {
                var request = new GroundPickupRequest(session.AccountId, session.CharacterId, coin.Number, run.RunId, run.RoomVersion);
                Assert.Equal(GroundPickupStatus.PickedUp, (await InTransaction(() => pickup.PickUpAsync(request, default))).Status);
                Assert.Equal(GroundPickupStatus.NothingThere, (await InTransaction(() => pickup.PickUpAsync(request, default))).Status);
            }
            var epicPickup = new GroundPickupRequest(session.AccountId, session.CharacterId, epic.Number, run.RunId, run.RoomVersion);
            var picked = await InTransaction(() => pickup.PickUpAsync(epicPickup, default));
            Assert.Equal(GroundPickupStatus.PickedUp, picked.Status);
            var awarded = await picked.Granted!.Container.GetAsync(picked.SlotIndex, default);
            Assert.NotNull(awarded);
            Assert.Equal(epic.ItemId, awarded.ItemId);
            Assert.Equal(epic.Durability, awarded.Snapshot.Durability);
            Assert.True(awarded.Snapshot.DisjointProhibited);
            Assert.Equal(GroundPickupStatus.NothingThere, (await InTransaction(() => pickup.PickUpAsync(epicPickup, default))).Status);

            var coinPlacement = await services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(490003519, default);
            Assert.NotNull(coinPlacement);
            var coinSpace = coinPlacement.Destination.Space;
            var coinBag = services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
                .GetStore(session.CharacterId, BusinessInventoryOwnership.StoreOf(coinSpace)).FindContainer(coinSpace);
            Assert.NotNull(coinBag);
            Assert.Equal(3, (await coinBag.GetAllAsync(default)).Where(x => x.ItemId == 490003519).Sum(x => x.Count));
            var cleared = runs.Find(session.CharacterId)!;
            Assert.True(cleared.ClearOpen);
            var settlements = services.GetRequiredService<IDungeonClearSettlementDomainService>();
            var start = await settlements.BeginAsync(session, cleared, default);
            Assert.Equal(ClearSettlementStartKind.Claimed, start.Kind);
            var attempt = Assert.IsType<ClearSettlementAttempt>(start.Attempt);
            Assert.Equal(4, attempt.Cards.Cards.Free.Slots.Count);
            Assert.All(attempt.Cards.Cards.Free.Slots, card => Assert.Null(card.Item));
            Assert.Equal(0, attempt.Cards.Cards.Free.Gold);
            Assert.Empty(attempt.Cards.Cards.Paid.Slots);
            Assert.Null(attempt.Cards.PaidFlipCost);
            Assert.Null(attempt.Cards.Cards.BlackDiamond);
            settlements.Finish(attempt);
            Assert.NotNull(runs.TryOpenCardLayout(session.CharacterId, cleared.RunId));
            Assert.NotNull(runs.TryClaimClearRewardCard(session.CharacterId, ClearRewardCardKind.Free, 0));
            Assert.Null(runs.TryClaimClearRewardCard(session.CharacterId, ClearRewardCardKind.Free, 0));
            Assert.Equal(3, (await services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(session.CharacterId, default)).Used);
            runs.End(session.CharacterId, cleared.RunId);
            Assert.Single(await transit.ReturnToTownAsync([new(session, 1, new(28, 0, 300, 200, 0))], default));
            const int ticket = 490002303;
            var grant = await InTransaction(() => services.GetRequiredService<IItemDeliveryDomainService>()
                .GrantToInventoryAsync(session.AccountId, session.CharacterId, [new(ticket, 1)], "epic-road-test", default,
                    mailOverflow: false, ItemDeliveryOptions.FullInventory));
            var slot = Assert.Single(grant.Inventory).Slot;
            var bag = services.GetRequiredService<IBusinessInventorySlotDomainService>().Get(session.CharacterId, slot).Container;
            Assert.Equal(ticket, (await bag.GetAsync(slot.Index, default))?.ItemId);
            await InTransaction(() => TestEffectFootprints.Run(session, foot => services
                .GetRequiredService<IEntryAllowanceItemDomainService>().UseEpicRoadTicketAsync(session, slot, clock.Now, foot, default)));
            Assert.Null(await bag.GetAsync(slot.Index, default));
            Assert.True(await InTransaction(() => domain.TryAddEntryAsync(session.AccountId, clock.Now, default)));
        });

        fixture.Sql("INSERT INTO characters(character_id,account_id,name,job,grow_type,level) VALUES(73,1,'same-account',0,0,85)");
        var nextSession = fixture.EnterWorld(1, 73, "epic-road-second-character");
        Assert.Equal((byte)11, await domain.RemainingAsync(nextSession.AccountId, clock.Now, default));
        Assert.Equal((byte)10, await domain.RemainingAsync(nextSession.AccountId, clock.Now.AddMinutes(1), default));

        ValueTask<DungeonEntryAttempt> Enter() => InTransaction(() =>
            services.GetRequiredService<IDungeonEntryRoutingDomainService>().EnterAsync(entry, default));
        ValueTask<MonsterDeathSettlementResult> Kill(DungeonRunState run, DungeonCellActorState actor) =>
            InTransaction(() => TestEffectFootprints.Run([session], cap =>
                services.GetRequiredService<IMonsterDeathDomainService>().SettleAsync(
                    new(session, [session], run.RunId, run.RoomVersion, actor.Sequence), cap, default)));
        async ValueTask<T> InTransaction<T>(Func<ValueTask<T>> apply)
        {
            await using var tx = fixture.Scope.Begin();
            var value = await apply();
            await tx.CommitAsync(default);
            return value;
        }
    }

    // The fixture chooses a real hit without changing the production row or drawing again per kill.
    private sealed class EpicRoadEpicDropFixture(IIndependentDropRuleService actual) : IIndependentDropRuleService
    {
        public int Initialize() => actual.Initialize();
        public bool Covers(MonsterDropRequest request) => actual.Covers(request);

        public IReadOnlyList<RolledDrop> Draw(MonsterDropRequest request, int playerLevel, int growthBonusPercent)
        {
            if (request.Context.DungeonId != IEpicRoadDomainService.DungeonId
                || request.MonsterCode is not (140019 or 140020 or 140021))
                return actual.Draw(request, playerLevel, growthBonusPercent);

            for (var seed = 0; seed < 256; seed++)
            {
                var drops = actual.Draw(request with { Context = request.Context with { Seed = seed } }, playerLevel, growthBonusPercent);
                if (drops.Any(drop => drop.Rarity == DropRarity.Epic))
                    return drops;
            }
            throw new InvalidDataException("No deterministic Epic Road equipment hit for this boss.");
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; } = new(2026, 12, 3, 5, 59, 0, TimeSpan.FromHours(8));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    private static EventChange Configure(DateTimeOffset now) => new(286, 0, "configure", "Epic Road", "Epic Road",
        "", "", "", now.AddDays(-1), now.AddDays(2));

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Closed_epic_road_never_creates_a_run_or_spends_fatigue(bool directed)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        await using var fixture = new LearningFixture(useArchive: true,
            configure: services => services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path }));
        await fixture.SeedAsync();
        fixture.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        var session = fixture.Session;
        var intent = directed ? DungeonEntryIntent.Directed(6004) : DungeonEntryIntent.Interactive;
        var entry = new DungeonEntryContext(6004, DungeonEntryFacts.None with { Intent = intent }, 0, 0,
            [new(session.AccountId, session.CharacterId, 0, true)]);
        const string fatigue = "SELECT COALESCE((SELECT used FROM character_fatigue WHERE character_id = 71), 0)";
        var initialFatigue = fixture.Scalar(fatigue);

        var attempt = await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var transaction = fixture.Scope.Begin();
            var result = await fixture.Services.GetRequiredService<IDungeonEntryRoutingDomainService>()
                .EnterAsync(entry, default);
            await transaction.CommitAsync(default);
            return result;
        });

        Assert.Null(attempt.Entry);
        Assert.Equal(DungeonEntryFailure.DungeonNotFound, attempt.Failure);
        Assert.Null(fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>().Find(session.CharacterId));
        Assert.Equal(initialFatigue, fixture.Scalar(fatigue));
    }
}
