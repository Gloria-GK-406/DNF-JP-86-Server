using System.Text.Json;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Mail;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.UseStackable;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Events;

public sealed class GrowthSupportEventTests
{
    private const int EventId = 2531;
    private const int Capsule = 10005046;
    private const int Reward = 10005927;
    private const string Subscriber = "growth-support.level-rewards";

    [PvfFact]
    public async Task Real_experience_item_crosses_the_milestone_and_the_player_can_claim_the_reward_mail()
    {
        using var fixture = new CeraShopFixture(useArchive: true);
        var host = fixture.Host;
        var now = host.Clock.GetUtcNow();
        await ChangeAsync(host, Configuration(host, 0, "configure", 60) with { Parameters = null });
        await ChangeAsync(host, new(EventId, 1, "enable"));
        var calendar = await host.Services.GetRequiredService<IEventManagementDomainService>()
            .GetEventInfoListAsync(new(1), now, default);
        Assert.Contains(calendar, entry => entry.EventId == EventId && entry.Description.Contains("60", StringComparison.Ordinal));
        PrepareCharacter(host, 1, now, 0);
        await UseCapsuleAsync(host);
        await DrainAsync(host);

        Assert.Equal(60, host.Scalar("SELECT level FROM characters WHERE character_id=1"));
        var opened = await MailboxTestWire.Command(host, new MailboxOpenRequest(GameMessageMetadata.Empty));
        var attachment = Assert.Single(Assert.Single(opened.Result.Inbox!.Messages).Attachments);
        Assert.Equal(Reward, attachment.ItemTemplateId);
        var claim = new MailboxClaimRequest(GameMessageMetadata.Empty, checked(0x40000000u + (uint)attachment.AttachmentId));
        var claimed = await MailboxTestWire.Command(host, claim);
        Assert.Equal(0, Assert.IsType<MailboxClaimResponse>(claimed.Reply).Error);
        var duplicate = await MailboxTestWire.Command(host, claim);
        Assert.NotEqual(0, Assert.IsType<MailboxClaimResponse>(duplicate.Reply).Error);
        Assert.Equal(1, host.Count(Reward));
    }

    [PvfFact]
    public async Task Account_keeps_its_first_character_and_deduplication_across_recrossings_and_new_seasons()
    {
        using var fixture = new CeraShopFixture(useArchive: true);
        var host = fixture.Host;
        var now = host.Clock.GetUtcNow();
        PrepareCharacter(host, 1, now, 0);
        PrepareCharacter(host, 2, now, 0);

        await ConfigureAsync(host, 0, "configure", 60, 61, 62);
        await RaiseLevelAsync(host, 2, 60);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await ChangeAsync(host, new(EventId, 1, "enable"));
        await DrainAsync(host);
        Assert.Equal(0, CountRewards(host));

        await RaiseLevelAsync(host, 1, 60);
        await DrainAsync(host);
        var mailbox = host.Services.GetRequiredService<IMailboxDomainService>();
        await WriteAsync(host, async () =>
        {
            var mail = Assert.Single(await mailbox.InboxAsync(new(1)));
            await mailbox.ClaimAsync(new(1), Assert.Single(mail.Attachments).Id);
            await mailbox.DeleteAsync(new(1), mail.Id);
        });

        await RaiseLevelAsync(host, 2, 61);
        await RaiseLevelAsync(host, 1, 59);
        await RaiseLevelAsync(host, 1, 61);
        await DrainAsync(host);
        Assert.Equal(2, CountRewards(host));
        Assert.Equal(0, host.Scalar("SELECT COUNT(*) FROM mailbox_messages WHERE receiver_character_id=2"));

        await ChangeAsync(host, new(EventId, 2, "disable"));
        await RaiseLevelAsync(host, 1, 62);
        await DrainAsync(host);
        Assert.Equal(2, CountRewards(host));

        await ConfigureAsync(host, 3, "new-season", 60);
        await ChangeAsync(host, new(EventId, 4, "enable"));
        await RaiseLevelAsync(host, 2, 59);
        await RaiseLevelAsync(host, 2, 60);
        await DrainAsync(host);
        Assert.Equal(3, CountRewards(host));
        Assert.Equal(1, host.Scalar("SELECT COUNT(*) FROM mailbox_messages WHERE receiver_character_id=2"));
    }

    [PvfFact]
    public async Task Multiple_tiers_and_mail_retries_commit_together_for_eligible_characters()
    {
        using var fixture = new CeraShopFixture(useArchive: true);
        var host = fixture.Host;
        var now = host.Clock.GetUtcNow();
        await ConfigureAsync(host, 0, "configure", 60, 61, 62);
        await ChangeAsync(host, new(EventId, 1, "enable"));

        PrepareCharacter(host, 1, now.AddDays(-2), 0);
        PrepareCharacter(host, 2, now, 1);
        await RaiseLevelAsync(host, 1, 61);
        await RaiseLevelAsync(host, 2, 61);
        await DrainAsync(host);
        Assert.Equal(0, CountRewards(host));

        PrepareCharacter(host, 1, now, 0);
        host.Sql("""
            CREATE TRIGGER block_growth_mail BEFORE INSERT ON mailbox_messages
            WHEN NEW.title LIKE '%Lv61' BEGIN SELECT RAISE(ABORT,'growth reward mail'); END;
            """);
        await RaiseLevelAsync(host, 1, 61);
        await DrainAsync(host);
        Assert.Equal(61, host.Scalar("SELECT level FROM characters WHERE character_id=1"));
        Assert.Equal(0, CountRewards(host));
        Assert.Equal(0, host.Scalar("SELECT COUNT(*) FROM mailbox_messages"));

        host.Sql("DROP TRIGGER block_growth_mail");
        host.Clock.Advance(TimeSpan.FromDays(2));
        await DrainAsync(host);
        Assert.Equal(2, CountRewards(host));
        Assert.Equal(2, host.Scalar("SELECT COUNT(*) FROM mailbox_messages WHERE receiver_character_id=1"));
        await RaiseLevelAsync(host, 1, 62);
        await DrainAsync(host);
        Assert.Equal(2, CountRewards(host));
    }

    [PvfFact]
    public async Task Gm_rejects_unknown_rewards_and_edits_to_an_enabled_season()
    {
        using var fixture = new CeraShopFixture(useArchive: true);
        var host = fixture.Host;
        await ChangeAsync(host, Configuration(host, 0, "configure", 60) with
        {
            Parameters = JsonSerializer.SerializeToElement(new[] { new { level = 60, itemId = int.MaxValue, count = 1 } }),
        });
        await Assert.ThrowsAsync<ArgumentException>(() => ChangeAsync(host, new(EventId, 1, "enable")));
        await ConfigureAsync(host, 1, "configure", 60);
        await ChangeAsync(host, new(EventId, 2, "enable"));
        await Assert.ThrowsAsync<ArgumentException>(() => ConfigureAsync(host, 3, "configure", 61));
    }

    private static void PrepareCharacter(ShopFixture host, int id, DateTimeOffset created, int hardcore)
    {
        var experience = host.ExperienceForLevel(60) - 1;
        host.Sql($"""
            UPDATE characters SET level=59,exp={experience},created_at={created.ToUnixTimeSeconds()} WHERE character_id={id};
            INSERT INTO character_condition(character_id,pc_room_state,is_hardcore_mode) VALUES({id},0,{hardcore})
            ON CONFLICT(character_id) DO UPDATE SET is_hardcore_mode=excluded.is_hardcore_mode;
            """);
    }

    private static async Task UseCapsuleAsync(ShopFixture host)
    {
        await host.Seed(69, Capsule, 1);
        var result = await host.Services.GetRequiredService<ICommandBus>()
            .SendAsync(WholeUse.Command(host.Services, host.Session, new(BusinessInventorySpace.Consumable, 4), Capsule));
        Assert.Equal(ItemUseStatus.Used, result.Status);
    }

    private static ValueTask<int> DrainAsync(ShopFixture host) =>
        host.Services.GetRequiredService<DomainEventDispatcher>().DrainOnceAsync(Subscriber);

    private static int CountRewards(ShopFixture host) => host.Scalar("SELECT COUNT(*) FROM event_growth_support_rewards");

    private static Task RaiseLevelAsync(ShopFixture host, int id, byte level) =>
        WriteAsync(host, async () =>
        {
            var character = host.Services.GetRequiredService<ICharacterDomainService>().Get(new(id));
            await character.SetLevelAsync(level, default);
        });

    private static EventChange Configuration(ShopFixture host, long revision, string action, params int[] levels)
    {
        var now = host.Clock.GetUtcNow();
        return new(EventId, revision, action, "成长支援", "成长支援", "", "", "", now.AddDays(-1), now.AddDays(1),
            JsonSerializer.SerializeToElement(levels.Select(level => new { level, itemId = Reward, count = 1 })));
    }

    private static Task ConfigureAsync(ShopFixture host, long revision, string action, params int[] levels) =>
        ChangeAsync(host, Configuration(host, revision, action, levels));

    private static Task ChangeAsync(ShopFixture host, EventChange change) =>
        WriteAsync(host, async () =>
        {
            var events = host.Services.GetRequiredService<IEventManagementDomainService>();
            await events.ChangeAsync(change, "test", host.Clock.GetUtcNow(), default);
        });

    private static Task WriteAsync(ShopFixture host, Func<Task> action) =>
        TestGameplay.RunAsync(host.Services, async () =>
        {
            await using var transaction = ((DomainTransactionScope)host.Services.GetRequiredService<IDomainTransactionAccessor>()).Begin();
            await action();
            await transaction.CommitAsync(default);
        });
}
