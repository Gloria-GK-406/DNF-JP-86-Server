using System.Buffers.Binary;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Mail;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class BossTowerDomainServiceTests
{
    [Fact]
    public async Task Daily_event_runs_from_recommended_clear_and_mail_claim_through_tower_completion_and_reset()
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
        Assert.Null(await CountClearsAsync(f, period));
        await EnableDailyEventAsync(f);
        await SettleOrdinaryAsync(f, practice: true);
        f.SetLevel(59);
        await SettleOrdinaryAsync(f);
        f.SetLevel(75);
        await SettleOrdinaryAsync(f);
        f.SetLevel(65);
        Assert.Null(await CountClearsAsync(f, period));

        for (var count = 1; count <= 5; count++)
        {
            await SettleOrdinaryAsync(f);
            Assert.Equal(count, await CountClearsAsync(f, period));
        }

        var mailbox = TestUseCase.Mailbox(f.Services);
        var ticket = Assert.Single(Assert.Single(await mailbox.InboxAsync(character)).Attachments);
        Assert.Equal(new MailAsset.Stackable(2749110, 1), ticket.Asset);
        Assert.Equal(0, f.Count(2749110));
        await ClaimActivityAttachmentAsync(f, ticket.Id);
        await ClaimActivityAttachmentAsync(f, ticket.Id);
        Assert.Equal(1, f.Count(2749110));

        await FinishDailyEventTowerAsync(f, rollBackFinalKill: true);
        Assert.Equal(0, f.Count(2749110));
        Assert.Single((await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments),
            attachment => attachment.Asset == new MailAsset.Stackable(2749094, 15));

        for (var count = 6; count <= 11; count++) await SettleOrdinaryAsync(f);
        Assert.Equal(10, await CountClearsAsync(f, period));
        var secondTicket = Assert.Single((await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments),
            attachment => attachment.Asset == new MailAsset.Stackable(2749110, 1) && attachment.Id != ticket.Id);
        await ClaimActivityAttachmentAsync(f, secondTicket.Id);
        await FinishDailyEventTowerAsync(f, rollBackFinalKill: false);
        Assert.Single((await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments),
            attachment => attachment.Asset == new MailAsset.Stackable(2749094, 15));

        f.Clock.Advance(TimeSpan.FromSeconds(1));
        var nextDay = reset.PeriodDay(f.Clock.GetUtcNow());
        Assert.Equal(period.AddDays(1), nextDay);
        Assert.Null(await CountClearsAsync(f, nextDay));
        await SettleOrdinaryAsync(f);
        Assert.Equal(1, await CountClearsAsync(f, nextDay));
        await f.Seed(65, 2749110, 1);
        await FinishDailyEventTowerAsync(f, rollBackFinalKill: false);
        Assert.Equal(2, (await mailbox.InboxAsync(character)).SelectMany(mail => mail.Attachments)
            .Count(attachment => attachment.Asset == new MailAsset.Stackable(2749094, 15)));
    }

    private static ValueTask ClaimActivityAttachmentAsync(ShopFixture f, long attachmentId)
    {
        var body = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(body, MailboxIds.Attachment(attachmentId));
        return DungeonExitLifecycleTests.WireOn(f, f.Connection, 0x005F, body);
    }

    private static async Task SettleOrdinaryAsync(ShopFixture f, bool practice = false)
    {
        var runId = CharacterDeathProtocolLifecycleTests.Enter(f, configure: layout => layout with { IsPractice = practice });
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

    private static async Task<int?> CountClearsAsync(ShopFixture f, DateOnly day) =>
        (await TestUseCase.ReadAsync(f.Services, () => f.Services.GetRequiredService<IUsageQuotaDomainService>()
            .ReadAsync(f.Session.CharacterId, UsageQuotaKey.DailyBossTower("recommended-clears", day), default)))?.UsedCount;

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
