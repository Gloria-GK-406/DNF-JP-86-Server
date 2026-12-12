using Dfo.Server.Application.Events;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Mail;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DailyBossTower;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class BossTowerDomainServiceTests
{
    [Fact]
    public async Task Daily_event_runs_from_recommended_clear_and_page_claim_through_tower_completion_and_reset()
    {
        using var f = Fixture(configure: services =>
        {
            services.AddSingleton<ISelectedCharacterCurrentViewDomainService, EntryFailureProbe.CompleteView>();
            services.AddSingleton<IDungeonDefinitionSource, DailyEventDungeonSource>();
            services.AddSingleton<IDungeonRankGradeSource, DailyEventDungeonSource>();
        });
        f.SetLevel(65);
        var character = f.Session.CharacterId;
        var reset = f.Services.GetRequiredService<IDailyResetRuleService>();
        var period = reset.PeriodDay(f.Clock.GetUtcNow());
        var boundary = reset.PeriodStart(f.Clock.GetUtcNow()).AddDays(1);
        f.Clock.Advance(boundary - f.Clock.GetUtcNow() - TimeSpan.FromSeconds(1));

        await SettleOrdinaryAsync(f);
        Assert.Null(await TicketProgressAsync(f));
        await ClaimTicketAsync(f, 0);
        Assert.Equal(0, f.Count(2749110));
        await EnableDailyEventAsync(f);
        await SettleOrdinaryAsync(f, practice: true);
        f.SetLevel(59);
        await SettleOrdinaryAsync(f);
        f.SetLevel(75);
        await SettleOrdinaryAsync(f);
        f.SetLevel(65);
        Assert.Equal(new(0, 0), await TicketProgressAsync(f));
        await ClaimTicketAsync(f, 0);
        Assert.Equal(0, f.Count(2749110));

        for (var count = 1; count <= 5; count++)
        {
            var before = f.Sender.Messages.Count;
            await SettleOrdinaryAsync(f);
            Assert.Equal(new(count, 0), await TicketProgressAsync(f));
            await f.Services.GetRequiredService<DomainEventDispatcher>().DrainOnceAsync("daily-boss-tower.ticket-progress");
            Assert.Contains(f.Sender.Messages.Skip(before).OfType<DailyBossTowerTicketProgressMessage>(),
                frame => frame.Progress == new DailyBossTowerTicketProgress(count, 0));
        }

        var mailbox = TestUseCase.Mailbox(f.Services);
        Assert.Empty(await mailbox.InboxAsync(character));
        Assert.Equal(0, f.Count(2749110));
        await ClaimTicketAsync(f, 1);
        await ClaimTicketAsync(f, 2);
        Assert.Equal(0, f.Count(2749110));
        for (var slot = 65; slot <= 120; slot++)
            await f.Seed(slot, 2000, 1);
        for (var slot = 3; slot <= 8; slot++)
            await f.Seed(slot, 2000, 1);
        await ClaimTicketAsync(f, 0);
        Assert.Equal(0, f.Count(2749110));
        Assert.Equal(new(5, 0), await TicketProgressAsync(f));
        await f.Seed(65, 2000, 0);
        await ClaimTicketAsync(f, 0);
        await ClaimTicketAsync(f, 0);
        Assert.Equal(1, f.Count(2749110));
        Assert.Equal(new(5, 1), await TicketProgressAsync(f));

        await FinishDailyEventTowerAsync(f, rollBackFinalKill: true);
        Assert.Equal(0, f.Count(2749110));
        Assert.Single((await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments),
            attachment => attachment.Asset == new MailAsset.Stackable(2749094, 15));

        for (var count = 6; count <= 11; count++) await SettleOrdinaryAsync(f, dungeonId: 194);
        Assert.Equal(new(10, 1), await TicketProgressAsync(f));
        await ClaimTicketAsync(f, 1);
        await ClaimTicketAsync(f, 1);
        Assert.Equal(1, f.Count(2749110));
        Assert.Equal(new(10, 3), await TicketProgressAsync(f));
        await FinishDailyEventTowerAsync(f, rollBackFinalKill: false);
        Assert.Equal(new MailAsset.Stackable(2749094, 15),
            Assert.Single(Assert.Single(await mailbox.InboxAsync(character)).Attachments).Asset);

        f.Clock.Advance(TimeSpan.FromSeconds(1));
        var nextDay = reset.PeriodDay(f.Clock.GetUtcNow());
        Assert.Equal(period.AddDays(1), nextDay);
        Assert.Equal(new(0, 0), await TicketProgressAsync(f));
        await ClaimTicketAsync(f, 1);
        Assert.Equal(0, f.Count(2749110));
        await SettleOrdinaryAsync(f);
        Assert.Equal(new(1, 0), await TicketProgressAsync(f));
        await f.Seed(65, 2749110, 1);
        await FinishDailyEventTowerAsync(f, rollBackFinalKill: false);
        Assert.Equal(2, (await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments)
            .Count(attachment => attachment.Asset == new MailAsset.Stackable(2749094, 15)));
    }

    private static ValueTask ClaimTicketAsync(ShopFixture f, uint tier)
    {
        var body = new byte[18];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), tier);
        return DungeonExitLifecycleTests.WireOn(f, f.Connection, 0x04AE, body);
    }

    private static async Task SettleOrdinaryAsync(ShopFixture f, bool practice = false, int dungeonId = 192)
    {
        var runId = CharacterDeathProtocolLifecycleTests.Enter(f, configure: layout => layout with { IsPractice = practice, DungeonId = dungeonId });
        if (!practice)
            await TestGameplay.RunAsync(f.Services, () =>
            {
                var runs = f.Services.DungeonRuns();
                var run = runs.Find(f.Session.CharacterId)!;
                Assert.NotNull(runs.TryOpenClear(f.Session.CharacterId, runId, run.RoomVersion));
                return Task.CompletedTask;
            });
        await DungeonExitLifecycleTests.WireOn(f, f.Connection, 0x002E, new byte[53]);
        await DungeonExitLifecycleTests.WireOn(f, f.Connection, 0x002E, new byte[53]);
        // The tower counts the clear in its own subscriber transaction after the settlement commits.
        var dispatcher = f.Services.GetRequiredService<DomainEventDispatcher>();
        foreach (var (group, subscribers) in f.Services.GetRequiredService<DomainEventRegistry>().Groups)
            if (subscribers.Any(subscriber => subscriber.PayloadType == typeof(DungeonClearSettled)))
                await dispatcher.DrainOnceAsync(group);
        await DungeonExitLifecycleTests.WireOn(f, f.Connection, 0x0048, [1, 2]);
    }

    private static Task EnableDailyEventAsync(ShopFixture f) => TestGameplay.RunAsync(f.Services, async () =>
    {
        var service = f.Services.GetRequiredService<IEventManagementDomainService>();
        var eventId = DailyBossTowerEvent.Definition.EventId;
        var defaults = DailyBossTowerEvent.Definition.InitialConfiguration;
        var now = f.Clock.GetUtcNow();
        await using var tx = Scope(f).Begin();
        await service.ChangeAsync(new(eventId, 0, "configure", defaults.Title, defaults.ShortName, defaults.Description,
                defaults.StartNotice, defaults.EndNotice, now.AddHours(-1), now.AddDays(2)),
            "test", now, default);
        await service.ChangeAsync(new(eventId, 1, "enable"), "test", now, default);
        Assert.Contains(await service.GetEventInfoListAsync(f.Session.AccountId, now, default), item => item.EventId == eventId);
        await tx.CommitAsync(default);
    });

    private static Task<DailyBossTowerTicketProgress?> TicketProgressAsync(ShopFixture f) =>
        TestUseCase.ReadAsync(f.Services, () => f.Services.GetRequiredService<IDailyBossTowerDomainService>()
            .ReadTicketProgressAsync(f.Session.CharacterId, f.Clock.GetUtcNow(), default));

    private static Task FinishDailyEventTowerAsync(ShopFixture f, bool rollBackFinalKill) =>
        TestGameplay.RunAsync(f.Services, async () =>
        {
            var tower = Tower(f);
            var run = Assert.IsType<BossTowerSnapshot>((await Enter(f)).Run);
            for (var floor = 1; floor <= 8; floor++)
            {
                Assert.Equal(floor, run.CurrentStage);
                var ctx = Context(run, f.Session);
                var uid = Assert.Single(run.Room.Actors).Uid;
                await tower.LoadAsync(ctx, default);
                await tower.StartAsync(ctx, default);
                ValueTask<BossTowerActionResult> Kill() =>
                    TestEffectFootprints.Run([f.Session], footprint => tower.KillAsync(ctx, uid, footprint, default));
                if (floor == 8 && rollBackFinalKill)
                {
                    await using (Scope(f).Begin())
                        Assert.True((await Kill()).SettlementCreated);
                    var delivery = f.Services.GetRequiredService<Dfo.Server.Abstractions.Inventory.IItemDeliveryDomainService>();
                    Assert.Equal(0, await TestUseCase.ReadAsync(f.Services,
                        () => delivery.PendingQuantityAsync(f.Session.CharacterId, 2749094, default)));
                    Assert.Null(tower.Find(f.Session)!.Completion);
                }
                var killed = await Kill();
                Assert.True(killed.Changed);
                Assert.False((await Kill()).Changed);
                if (floor < 8)
                    run = Assert.IsType<BossTowerSnapshot>((await tower.NextLevelAsync(ctx, byte.MaxValue, byte.MaxValue, default)).Run);
                else
                {
                    Assert.True(killed.SettlementCreated);
                    Assert.Equal(TowerEndReason.Completed, killed.Run!.Completion!.Reason);
                    await TestEffectFootprints.Run([f.Session], footprint => tower.LeaveAsync(ctx, false, footprint, default));
                }
            }
        });

    private sealed class DailyEventDungeonSource : IDungeonDefinitionSource, IDungeonRankGradeSource
    {
        public DungeonRankGrades Load() => new([]);

        public ValueTask<DungeonDefinition?> GetAsync(int dungeonId, CancellationToken ct) =>
            ValueTask.FromResult<DungeonDefinition?>(new DungeonDefinition(dungeonId, "fixture", 50, true, [])
            {
                RecommendedLevels = [55, 70],
            });
    }
}
