using System.Text.Json;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class ActivityCombinationTests
{
    [Fact]
    public async Task Weekly_attendance_online_wallet_and_five_hot_time_stages_are_independent_on_one_host()
    {
        const string hotTime = "hot-time";
        var settings = new Dictionary<string, string?>
        {
            ["OnlineTimeReward:Enabled"] = "true",
            ["OnlineTimeReward:IntervalMinutes"] = "2",
            ["OnlineTimeReward:Cera"] = "10",
            ["OnlineTimeReward:TokenCera"] = "30",
            ["OnlineTimeReward:Notice"] = "true",
        };
        await using var server = await ManagedEventBaselineHost.StartAsync(overrides: settings);
        await server.SeedPlayerAsync();
        var hotWindowEnd = server.Now.AddMinutes(3);
        var hotParameters = JsonSerializer.SerializeToElement(new
        {
            limit = 8,
            stages = Enumerable.Range(1, 5).Select(threshold => new
            {
                threshold, experiencePercent = threshold * 20, restore = threshold >= 4 ? 2 : 0,
            }),
        });
        using (var response = await server.ChangeAsGmAsync(new EventChange(509, 0, "configure", "疲劳燃烧", "热时", "", "", "",
            server.Now.AddMinutes(-1), hotWindowEnd, hotParameters)))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        using (var response = await server.ChangeAsGmAsync(new EventChange(509, 1, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.SetAsync(ManagedEvents.Attendance, EventOperation.Configure, ManagedEventBaselineHost.Edit(ManagedEvents.Attendance));
        await server.SetAsync(ManagedEvents.Attendance, EventOperation.Enable);
        await server.ConnectPlayerAsync();

        var walletBefore = await server.ReadCombinedWalletAsync();
        await server.RunOnlineTimeRewardTickAsync();
        Assert.Equal(walletBefore, await server.ReadCombinedWalletAsync());
        await server.ClaimAttendanceAsync(succeeds: false);
        Assert.Empty(await server.DailyAttendanceInboxAsync(new(1)));

        for (var stage = 1; stage <= 5; stage++)
        {
            await server.SpendForHotTimeAsync(1);
            Assert.Equal(stage, (await server.ReadHotTimeAsync()).Stage);
        }
        var fatigue = await server.ReadHotTimeFatigueAsync();
        Assert.Equal((1, 5), (fatigue.Used, fatigue.ConsumedToday));
        Assert.Equal(0, (await server.ReadCombinedWeeklyAsync()).RecommendedClears);

        for (var clears = 1; clears <= 4; clears++)
        {
            await server.SettleDailyAttendanceRunAsync();
            Assert.Equal(clears, (await server.ReadCombinedWeeklyAsync()).RecommendedClears);
        }
        await server.ClaimAttendanceAsync();
        await server.ClaimAttendanceAsync(succeeds: false);
        var mail = Assert.Single(await server.DailyAttendanceInboxAsync(new(1)));
        var attachment = Assert.Single(mail.Attachments);
        Assert.Equal(new MailAsset.Stackable(3, 1), attachment.Asset);
        await server.TakeDailyAttendanceMailAsync(new(1), attachment.Id);
        Assert.True(Assert.Single(Assert.Single(await server.DailyAttendanceInboxAsync(new(1))).Attachments).Claimed);
        Assert.Equal(5, (await server.ReadHotTimeAsync()).Stage);

        server.Now = server.Now.AddMinutes(2);
        await server.RunOnlineTimeRewardTickAsync();
        await server.RunOnlineTimeRewardTickAsync();
        Assert.Equal(walletBefore with { Cera = walletBefore.Cera + 10, TokenCera = walletBefore.TokenCera + 30 },
            await server.ReadCombinedWalletAsync());
        Assert.Equal(5, (await server.ReadHotTimeAsync()).Stage);

        server.Now = hotWindowEnd;
        Assert.Equal("expired", (await server.ReadAsync(hotTime)).Status);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(1, (await server.ReadCombinedWeeklyAsync()).AttendanceCount);
        await server.ConnectPlayerAsync();
        await server.RunOnlineTimeRewardTickAsync();
        Assert.Equal(walletBefore.Cera + 10, (await server.ReadCombinedWalletAsync()).Cera);
        Assert.Equal(1, (await server.ReadCombinedWeeklyAsync()).AttendanceCount);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal ValueTask<WeeklyAttendanceState> ReadCombinedWeeklyAsync() =>
        Get<IWeeklyAttendanceDomainService>().StateAsync(Session.AccountId, Now, default);

    internal async Task<AccountCeraBalances> ReadCombinedWalletAsync() =>
        (await Get<IAccountWalletDomainService>().ReadAsync(Session.AccountId, default))!;

    internal ValueTask<ScheduledGameplayTaskResult> RunOnlineTimeRewardTickAsync() => Get<ICommandBus>().SendInternalAsync(
        new ScheduledGameplayTaskCommand(OnlineTimeRewardJob.TaskId, new() { Requested = Now }, 1),
        new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer), "test:activity-combination"), default);
}
