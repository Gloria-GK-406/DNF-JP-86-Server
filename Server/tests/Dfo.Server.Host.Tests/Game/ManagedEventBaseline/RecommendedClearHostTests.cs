using System.Net;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class RecommendedClearHostTests
{
    private const string Type = "recommended-clear";
    private const int Reward = 3;
    private static int EventId => RecommendedClearEvent.Definition.EventId;

    [Fact]
    public async Task Calendar_clear_tiers_native_mailbox_claim_and_character_daily_reset()
    {
        await using var server = await StartAsync();
        await server.SeedPlayerAsync();
        await server.PrepareSecondCharacterAsync();
        await server.ConnectPlayerAsync();

        Assert.False((await server.ReadAsync(Type)).Enabled);
        await ConfigureAsync(server);
        await server.ClearForRecommendedEventAsync();
        Assert.Empty(await server.ReadRecommendedClearsAsync());

        await EnableAsync(server);
        var calendar = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
        Assert.Contains(calendar.Information, entry => entry.EventId == EventId && entry.Description.Contains("1、3、6"));
        Assert.Empty(await server.InboxAsync());

        await server.ClearForRecommendedEventAsync(cleared: false);
        await server.ClearForRecommendedEventAsync(practice: true);
        await server.ClearForRecommendedEventAsync(dungeonId: 2);
        await server.ClearForRecommendedEventAsync(dungeonId: 100);
        Assert.Empty(await server.ReadRecommendedClearsAsync());
        Assert.Equal(0, await server.DrainRecommendedClearMailAsync());

        await server.ClearForRecommendedEventAsync();
        await server.RepeatClearResultAsync();
        await server.ReplayRecommendedClearAsync();
        var first = Assert.Single(await DeliverAsync(server, 1, 3));
        var alarmCount = await server.DrainMailAlarmAsync();
        Assert.True(alarmCount > 0);
        Assert.Contains(server.SelectedFrames, frame => frame[0] == 0 && frame[1] == 0x63 && frame[2] == 0);

        var opened = await server.OpenMailboxAsync();
        Assert.Null(opened.Failure);
        Assert.NotNull(opened.Result.Inbox);
        var attachment = Assert.Single(first.Attachments);
        var claimed = await server.ClaimAttachmentAsync(attachment.Id);
        Assert.Equal(0, Assert.IsType<MailboxClaimResponse>(claimed.Reply).Error);
        Assert.NotNull(claimed.Result.Assets);
        var duplicate = await server.ClaimAttachmentAsync(attachment.Id);
        Assert.NotEqual(0, Assert.IsType<MailboxClaimResponse>(duplicate.Reply).Error);

        for (var i = 2; i <= 7; i++)
            await server.ClearForRecommendedEventAsync();

        await DeliverAsync(server, 2, 3, 5, 10);
        var offset = IDailyResetRuleService.BusinessOffset;
        var today = DateOnly.FromDateTime(server.Now.ToOffset(offset).Date);
        Assert.Equal([ManagedEventBaselineHost.RecommendedDayRow(today, 6)], await server.ReadRecommendedClearsAsync());

        await server.ConnectPlayerAsync(characterId: 47);
        Assert.Empty(await server.InboxAsync());
        await server.ClearForRecommendedEventAsync();
        await DeliverAsync(server, 1, 3);

        await server.ConnectPlayerAsync();
        Assert.Equal(3, (await server.InboxAsync()).Count);
        server.Now = new DateTimeOffset(today.AddDays(1).ToDateTime(new TimeOnly(6, 0)), offset).AddSeconds(-1);
        await server.ClearForRecommendedEventAsync();
        Assert.Equal(0, await server.DrainRecommendedClearMailAsync());
        server.Now = server.Now.AddSeconds(1);
        await server.ClearForRecommendedEventAsync();
        await DeliverAsync(server, 1, 3, 3, 5, 10);

        await server.SetAsync(Type, EventOperation.Disable);
        await server.ClearForRecommendedEventAsync();
        Assert.Equal(0, await server.DrainRecommendedClearMailAsync());
        Assert.Equal([ManagedEventBaselineHost.RecommendedDayRow(today, 7),
            ManagedEventBaselineHost.RecommendedDayRow(today.AddDays(1), 1)], await server.ReadRecommendedClearsAsync());
    }

    [Fact]
    public async Task Failed_mail_delivery_can_retry_after_disable_without_recounting_the_clear()
    {
        await using var server = await StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await ConfigureAsync(server);
        await EnableAsync(server);

        await server.SimulateMailWriteFailureAsync(true);
        await server.ClearForRecommendedEventAsync();
        Assert.Single(await server.ReadRecommendedClearsAsync());
        await server.DrainRecommendedClearMailAsync();
        Assert.Empty(await server.InboxAsync());

        await server.SetAsync(Type, EventOperation.Disable);
        await server.SimulateMailWriteFailureAsync(false);
        server.Now = server.Now.AddMinutes(2);
        await DeliverAsync(server, 1, 3);
        Assert.Equal(0, await server.DrainRecommendedClearMailAsync());
    }

    [Fact]
    public async Task Enable_rejects_rewards_without_a_stackable_mail_route()
    {
        await using var server = await StartAsync(27312);
        await ConfigureAsync(server);
        var configured = await server.ReadAsync(Type);
        using var response = await server.ChangeAsGmAsync(new(EventId, configured.Revision, "enable"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False((await server.ReadAsync(Type)).Enabled);
    }

    private static Task<ManagedEventBaselineHost> StartAsync(int reward = Reward) =>
        ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            GmMailTestContent.Register(services);
            services.AddSingleton<IDungeonDefinitionSource, TestDungeons>();
            services.AddSingleton(TestRequired.Absent<IGuildMonthlyContributionDomainService>(
                (method, _) => method.Name == nameof(IGuildMonthlyContributionDomainService.RecordClearAsync)
                    ? ValueTask.CompletedTask : null));
        }, overrides: new Dictionary<string, string?>
        {
            ["RecommendedClear:Tiers:0:Clears"] = "1",
            ["RecommendedClear:Tiers:0:ItemId"] = reward.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RecommendedClear:Tiers:0:Count"] = "3",
            ["RecommendedClear:Tiers:1:Clears"] = "3",
            ["RecommendedClear:Tiers:1:ItemId"] = Reward.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RecommendedClear:Tiers:1:Count"] = "5",
            ["RecommendedClear:Tiers:2:Clears"] = "6",
            ["RecommendedClear:Tiers:2:ItemId"] = Reward.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RecommendedClear:Tiers:2:Count"] = "10",
        });

    private static Task ConfigureAsync(ManagedEventBaselineHost server) =>
        server.SetAsync(Type, EventOperation.Configure, new("适正通关", "适正通关", "", "", "",
            server.Now.AddHours(-1), server.Now.AddDays(2), null));

    private static async Task EnableAsync(ManagedEventBaselineHost server)
    {
        var configured = await server.ReadAsync(Type);
        using var response = await server.ChangeAsGmAsync(new(EventId, configured.Revision, "enable"));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
    }

    private static async Task<IReadOnlyList<MailView>> DeliverAsync(ManagedEventBaselineHost server, int newlyDue,
        params int[] expectedCounts)
    {
        Assert.Equal(newlyDue, await server.DrainRecommendedClearMailAsync());
        var mail = await server.InboxAsync();
        var rewards = mail.Select(message => Assert.IsType<MailAsset.Stackable>(Assert.Single(message.Attachments).Asset)).ToArray();
        Assert.All(rewards, item => Assert.Equal(Reward, item.ItemId));
        Assert.Equal(expectedCounts.Order(), rewards.Select(item => item.Count).Order());
        return mail;
    }

    private sealed class TestDungeons : IDungeonDefinitionSource
    {
        public ValueTask<DungeonDefinition?> GetAsync(int dungeonId, CancellationToken ct) =>
            ValueTask.FromResult<DungeonDefinition?>(dungeonId switch
            {
                1 or 100 => new(dungeonId, "fixture", 80, true, [], 86) { RecommendedLevels = [80, 86] },
                2 => new(dungeonId, "fixture", 17, true, [], 25) { RecommendedLevels = [17, 25] },
                _ => null,
            });
    }
}
