using System.Buffers.Binary;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.Tests.Scheduling;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dfo.Server.Host.Tests.Game;

public sealed class OnTimeRewardTests
{
    private const int GamePort = 21011;
    private static readonly DateTimeOffset Due = new(2026, 10, 14, 22, 0, 0, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<string, string?> Settings = new Dictionary<string, string?>
    {
        ["OnTimeReward:Enabled"] = "true",
        ["OnTimeReward:Time"] = "07:00",
        ["OnTimeReward:UtcOffsetMinutes"] = "540",
        ["OnTimeReward:Gold"] = "10000",
        ["OnTimeReward:ItemId"] = "3037",
        ["OnTimeReward:ItemCount"] = "5",
    };

    [Fact]
    public async Task Daily_schedule_notifies_the_online_player_and_mailbox_claims_both_rewards_once()
    {
        var clock = new SchedulerClock();
        await using var host = await GmTestHost.StartAsync(clock: clock, configuration: Settings,
            configureServices: services =>
            {
                RecordedOutbound.AddTo(services);
                foreach (var registration in services.Where(service => service.ServiceType == typeof(ScheduledTaskRegistration)
                    && service.ImplementationInstance is not ScheduledTaskRegistration { Id: OnTimeRewardRegistration.TaskId }).ToArray())
                    services.Remove(registration);
            });
        var outbound = host.Services.GetRequiredService<RecordedOutbound>();
        await GmTestPlayers.SeedAsync(host);
        await host.ExecuteAsync("INSERT INTO character_stats(character_id,carried_gold) VALUES(1,0);");
        var online = await ConnectAsync(host, 1);
        GmTestPlayers.Publish(host, online, 1, 1, GamePort);
        var loading = await ConnectAsync(host, 2);
        var selection = SelectedSessionIdentity.Create(new(2), new(2), loading.Connection.ConnectionId, loading.Generation, GamePort);
        TestGameplay.Run(host.Services, () => host.Services.GetRequiredService<ISelectedSessionDomainService>().Select(selection));
        var gone = await ConnectAsync(host, 3);
        GmTestPlayers.Cleanup(host, GmTestPlayers.Publish(host, gone, 3, 3, GamePort));
        var fenced = await ConnectAsync(host, 4);
        var fencedSession = GmTestPlayers.Publish(host, fenced, 4, 4, GamePort);
        TestGameplay.Run(host.Services, () => host.Services.GetRequiredService<ISelectedSessionDomainService>().Fence(fencedSession));
        Assert.Equal(online.Connection.ConnectionId,
            Assert.Single(host.Services.GetRequiredService<IInWorldSessionSnapshotQuery>().EnteredBy(Due)).ConnectionId);
        Assert.Empty(await host.ReadAsync("SELECT scheduled_at FROM on_time_reward_occurrences;"));

        clock.Advance(Due - clock.GetUtcNow());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!outbound.MessagesFor(online.Connection.ConnectionId).OfType<MailboxAlarm>().Any())
            await Task.Delay(20, timeout.Token);

        Assert.Equal(["1"], await host.ReadAsync("SELECT recipient_count FROM on_time_reward_occurrences;"));
        Assert.Equal(["1"], await host.ReadAsync("SELECT receiver_character_id FROM mailbox_messages;"));
        Assert.Empty(outbound.MessagesFor(loading.Connection.ConnectionId).OfType<MailboxAlarm>());

        var opened = await MailboxAsync(host, online.Connection, 0x0060, [], 1);
        Assert.Equal(0, Assert.IsType<MailboxOpenResponse>(opened.Reply).Error);
        Assert.Single(opened.Result.Inbox!.Messages);
        var mail = Assert.Single(await TestUseCase.Mailbox(host.Services).InboxAsync(new(1)));
        Assert.Equal(0, mail.SenderCharacterId);
        Assert.Equal(Due.AddDays(30), mail.ExpiresAt);
        Assert.Equal(new MailAsset.Gold(10_000), mail.Attachments.Single(x => x.Asset is MailAsset.Gold).Asset);
        Assert.Equal(new MailAsset.Stackable(3037, 5), mail.Attachments.Single(x => x.Asset is MailAsset.Stackable).Asset);

        ushort ordinal = 2;
        foreach (var attachment in mail.Attachments)
        {
            var body = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(body, MailboxIds.Attachment(attachment.Id));
            var claim = await MailboxAsync(host, online.Connection, 0x005F, body, ordinal++);
            Assert.Equal(0, Assert.IsType<MailboxClaimResponse>(claim.Reply).Error);
            var repeat = await MailboxAsync(host, online.Connection, 0x005F, body, ordinal++);
            Assert.NotEqual(0, Assert.IsType<MailboxClaimResponse>(repeat.Reply).Error);
        }
        Assert.Equal(["10000"], await host.ReadAsync("SELECT carried_gold FROM character_stats WHERE character_id=1;"));
        Assert.Equal(["5"], await host.ReadAsync("""
            SELECT SUM(count) FROM item_slots WHERE owner_scope='account' AND owner_id=1 AND list_type=240 AND kind='template' AND id=3037;
            """));
        Assert.All(Assert.Single(await TestUseCase.Mailbox(host.Services).InboxAsync(new(1))).Attachments, attachment => Assert.True(attachment.Claimed));
    }

    [Fact]
    public async Task Failed_batch_rolls_back_and_replays_at_most_once_across_restart()
    {
        var directory = GmTestHost.NewDirectory();
        var clock = new SchedulerClock();
        await using (var host = await StartControlledAsync(directory, clock))
        {
            await GmTestPlayers.SeedAsync(host);
            await EnterAsync(host, 1, 1);
            await EnterAsync(host, 2, 2);
            clock.Advance(Due - clock.GetUtcNow() + TimeSpan.FromSeconds(1));
            await EnterAsync(host, 3, 3);
            Assert.Equal([1, 2], host.Services.GetRequiredService<IInWorldSessionSnapshotQuery>()
                .EnteredBy(Due).Select(session => session.AccountId.Value).Order());

            await host.ExecuteAsync("""
                CREATE TRIGGER on_time_delivery_failure BEFORE INSERT ON mailbox_messages
                WHEN EXISTS (SELECT 1 FROM mailbox_messages) BEGIN SELECT RAISE(ABORT,'simulated delivery failure'); END;
                """);
            var error = await Assert.ThrowsAnyAsync<Exception>(() => DispatchAsync(host, Due, 1));
            Assert.Contains("simulated delivery failure", error.ToString());
            Assert.Empty(await host.ReadAsync("SELECT scheduled_at FROM on_time_reward_occurrences;"));
            Assert.Empty(await host.ReadAsync("SELECT receiver_character_id FROM mailbox_messages;"));

            await host.ExecuteAsync("DROP TRIGGER on_time_delivery_failure;");
            await DispatchAsync(host, Due, 2);
            await DispatchAsync(host, Due, 3);
            Assert.Equal(["2"], await host.ReadAsync("SELECT recipient_count FROM on_time_reward_occurrences;"));
            Assert.Equal(["1", "2"], await host.ReadAsync("SELECT receiver_character_id FROM mailbox_messages ORDER BY receiver_character_id;"));
        }

        var newClock = new SchedulerClock();
        await using var restarted = await StartControlledAsync(directory, newClock);
        await restarted.ExecuteAsync("INSERT INTO characters(character_id,account_id,name,slot_index) VALUES(60,1,'alternate',4);");
        await EnterAsync(restarted, 1, 60);
        newClock.Advance(Due - newClock.GetUtcNow());
        await DispatchAsync(restarted, Due, 1);
        Assert.Equal(["1", "2"], await restarted.ReadAsync("SELECT receiver_character_id FROM mailbox_messages ORDER BY receiver_character_id;"));

        var next = Due.AddDays(1);
        newClock.Advance(next - newClock.GetUtcNow() + TimeSpan.FromSeconds(31));
        await DispatchAsync(restarted, next, 1);
        Assert.Equal(["2"], await restarted.ReadAsync("SELECT recipient_count FROM on_time_reward_occurrences;"));
        Assert.Equal(["1", "2"], await restarted.ReadAsync("SELECT receiver_character_id FROM mailbox_messages ORDER BY receiver_character_id;"));
    }

    private static Task<GmTestHost> StartControlledAsync(string directory, SchedulerClock clock) =>
        GmTestHost.StartAsync(directory: directory, clock: clock, configuration: Settings, configureServices: services =>
        {
            RecordedOutbound.AddTo(services);
            services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService)
                && service.ImplementationType == typeof(ScheduledTaskHostedService)));
        });

    private static async Task EnterAsync(GmTestHost host, int account, int character)
    {
        var user = await ConnectAsync(host, account);
        GmTestPlayers.Publish(host, user, account, character, GamePort);
    }

    private static async Task<OnlineUserSnapshot> ConnectAsync(GmTestHost host, int account)
    {
        var user = await GmTestPlayers.ConnectAsync(host, account, GamePort);
        host.Services.GetRequiredService<RecordedOutbound>().Connections.Add(user.Connection);
        return user;
    }

    private static async Task DispatchAsync(GmTestHost host, DateTimeOffset scheduledAt, int attempt)
    {
        var state = new ScheduledTaskRunState();
        state.Reset(scheduledAt);
        await host.Services.GetRequiredService<ICommandBus>().SendInternalAsync(
            new ScheduledGameplayTaskCommand(OnTimeRewardRegistration.TaskId, state, attempt),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                "test:on-time-reward", InternalCommandCancellation.BodyOnly), default);
    }

    private static async Task<GameMailboxOutcome> MailboxAsync(GmTestHost host, NetworkConnectionContext connection,
        ushort type, byte[] body, ushort ordinal)
    {
        var registration = host.Services.GetServices<GameMessageDecoderRegistration>().Single(row => row.Selector == 1 && row.Type == type);
        var decoder = (IGameMessageDecoder)host.Services.GetRequiredService(registration.DecoderType);
        var metadata = new GameMessageMetadata(1, type, 0, ordinal) { InboundOrdinal = ordinal, SequenceIsFresh = true };
        var message = decoder.Decode(metadata.WithRawBody(body), body)!;
        return await host.Services.GetRequiredService<ICommandBus>().SendAsync(new GameMailboxCommand(new(connection), message));
    }
}
