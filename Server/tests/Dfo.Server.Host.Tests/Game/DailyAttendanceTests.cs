using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Host.Tests.Game.ManagedEventBaseline;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game;

[Trait("Category", "Unit")]
public sealed class DailyAttendanceTests
{
    private const string Activity = "daily-attendance";

    [Fact]
    public async Task Dungeon_result_and_native_claim_award_daily_and_cumulative_mail_once_per_account()
    {
        var rewards = new FixtureRewards();
        await using var host = await ManagedEventBaselineHost.StartAsync(
            configureServices: services => services.AddSingleton<IDailyAttendanceDefinitionSource>(rewards));
        await host.SeedPlayerAsync();
        await host.AddDailyAttendanceAlternateAsync();
        await host.ConnectPlayerAsync();
        Assert.Null(await host.ReadDailyAttendanceAsync());
        Assert.DoesNotContain(await host.EntryAsync(), frame => frame.Contains("0:049D"));

        var edit = ManagedEventBaselineHost.Edit(Activity) with { End = host.Now.AddDays(40) };
        await host.SetAsync(Activity, EventOperation.Configure, edit);
        await host.SetAsync(Activity, EventOperation.Enable);
        var entry = await host.EntryAsync();
        var calendar = ReadEntryFrame(entry, "0:006C");
        Assert.Equal(1, calendar[^51]);
        Assert.Equal(2370, BinaryPrimitives.ReadUInt16LittleEndian(calendar.AsSpan(calendar.Length - 50)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(calendar.AsSpan(calendar.Length - 48)));
        Assert.All(calendar[^44..], value => Assert.Equal(0, value));
        CheckState(ReadEntryFrame(entry, "0:049D"), 0, 0, 0, 0, 0);
        Assert.Empty(await host.ClaimDailyAttendanceAsync(stale: true));
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 0, 0, 0, 0, 0);
        Assert.Empty(await host.DailyAttendanceInboxAsync(new(1)));

        Assert.Empty(await host.SettleDailyAttendanceRunAsync(cleared: false));
        Assert.Empty(await host.SettleDailyAttendanceRunAsync(practice: true));
        CheckState(StateFrame(await host.SettleDailyAttendanceRunAsync(repeat: true)), 0, 1, 0, 0, 0);
        Assert.Empty(await host.DailyAttendanceInboxAsync(new(1)));
        await host.VerifyDailyAttendanceClearRollbackAsync();
        Assert.Equal(1, (await host.ReadDailyAttendanceAsync())!.AttendedDays);
        Assert.Equal(3, Asset(Assert.Single(await host.DailyAttendanceInboxAsync(new(1)))).ItemId);
        Assert.Empty(await host.SettleDailyAttendanceRunAsync());

        var nextReset = new DateTimeOffset(2035, 6, 13, 6, 0, 0, TimeSpan.FromHours(8));
        host.Now = nextReset.AddSeconds(-1);
        Assert.Equal(2, (await host.ReadDailyAttendanceAsync())!.RecommendedClears);
        host.Now = nextReset;
        var returned = await host.TownReturnAsync();
        CheckState(ReadEntryFrame(returned, "0:049D"), 1, 0, 0, 0, 0);

        // Keep the early stages available at once to check that a click claims one stage in order.
        for (var day = 2; day <= 28; day++)
        {
            await host.SettleDailyAttendanceRunAsync();
            var frames = await host.SettleDailyAttendanceRunAsync();
            CheckState(StateFrame(frames), day, 2, day >= 5 ? 1u : 0u, day >= 15 ? 1u : 0u, day >= 20 ? 1u : 0u);
            host.Now = host.Now.AddDays(1);
        }
        Assert.Empty(await host.SettleDailyAttendanceRunAsync());
        Assert.Equal(28, (await host.DailyAttendanceInboxAsync(new(1))).Count);

        await host.ConnectPlayerAsync(characterId: 49);
        Assert.Equal(28, (await host.ReadDailyAttendanceAsync())!.AttendedDays);
        Assert.Empty(await host.DailyAttendanceInboxAsync(new(49)));
        Assert.Empty(await host.ClaimDailyAttendanceAsync(stale: true));
        await host.VerifyDailyAttendanceClaimRollbackAsync();
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 28, 0, 2, 1, 1);
        var first = Assert.Single(await host.DailyAttendanceInboxAsync(new(49)));
        Assert.Equal(3033, Asset(first).ItemId);
        var receipt = await host.TakeDailyAttendanceMailAsync(new(49), Assert.Single(first.Attachments).Id);
        Assert.Contains(receipt.Changes, change => change.ItemId == 3033 && change.Count == 1);
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 28, 0, 2, 2, 1);
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 28, 0, 2, 2, 2);
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 28, 0, 2, 2, 2);
        Assert.Equal(new[] { 3033, 3034, 3035 }, (await host.DailyAttendanceInboxAsync(new(49)))
            .Select(Asset).Select(asset => asset.ItemId).Order());

        await host.SetAsync(Activity, EventOperation.Disable);
        Assert.Null(await host.ReadDailyAttendanceAsync());
        Assert.Empty(await host.SettleDailyAttendanceRunAsync());
        CheckClaim(await host.ClaimDailyAttendanceAsync(), 0, 0, 0, 0, 0);
        await host.SetAsync(Activity, EventOperation.Enable);
        Assert.Equal(28, (await host.ReadDailyAttendanceAsync())!.AttendedDays);
        await host.SetAsync(Activity, EventOperation.NewPeriod, edit);
        await host.SetAsync(Activity, EventOperation.Enable);
        Assert.Equal(0, (await host.ReadDailyAttendanceAsync())!.AttendedDays);
    }

    [PvfFact]
    [Trait("Category", "Integration")]
    public async Task Dev_archive_enables_the_event_and_pays_the_first_daily_reward_from_the_script()
    {
        var path = new PvfContentOptions().ResolveArchivePath()!;
        await using var host = await GmTestHost.StartAsync(realContent: true,
            configuration: new Dictionary<string, string?> { ["Pvf:ArchivePath"] = path });
        await GmTestPlayers.SeedAsync(host);
        await host.ExecuteAsync("UPDATE characters SET level=60 WHERE character_id=1;");
        var source = host.Services.GetRequiredService<IDailyAttendanceDefinitionSource>();
        var definition = await source.ReadAsync(default);
        Assert.Equal(28, definition.DailyRewards.Length);
        Assert.Equal(new[] { 5, 15, 20 }, definition.CumulativeRewards.Select(reward => reward.AttendanceNo));
        Assert.Equal(490003342, definition.DailyRewards[0].ItemId);
        Assert.Equal(new[] { 490003353, 490003354, 490003355 }, definition.CumulativeRewards.Select(reward => reward.ItemId));
        var csrf = await host.SignInAsync();
        var now = DateTimeOffset.UtcNow;
        foreach (var change in new[]
        {
            new EventChange(2370, 0, "configure", "随时出席", "出席", "", "", "", now.AddHours(-1), now.AddHours(1)),
            new EventChange(2370, 1, "enable"),
        })
        {
            using var response = await host.PostAsync("/api/gm/v1/events", csrf, change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        var attendance = host.Services.GetRequiredService<IDailyAttendanceDomainService>();
        var first = Guid.NewGuid();
        async Task<bool> Clear(Guid run, int dungeon, int level, DateTimeOffset at) =>
            await TestGameplay.RunAsync(host.Services, () => TestUseCase.RunAsync(host.Services,
                () => attendance.RecordClearAsync(new(1), new(1), run, dungeon, level, at, default)));
        const int recommendedDungeon = 88;
        Assert.False(await Clear(Guid.NewGuid(), recommendedDungeon, 86, now));
        Assert.False(await Clear(Guid.NewGuid(), recommendedDungeon, 16, now));
        Assert.True(await Clear(first, recommendedDungeon, 60, now));
        Assert.False(await Clear(first, recommendedDungeon, 60, now));
        Assert.True(await Clear(Guid.NewGuid(), recommendedDungeon, 60, now));
        Assert.Equal(1, (await attendance.StateAsync(new(1), now, default))!.AttendedDays);
        Assert.Null(await attendance.StateAsync(new(1), now.AddHours(2), default));
        Assert.False(await Clear(Guid.NewGuid(), recommendedDungeon, 60, now.AddHours(2)));
        var mail = Assert.Single(await TestUseCase.Mailbox(host.Services).InboxAsync(new(1)));
        Assert.Equal(definition.DailyRewards[0].ItemId, Asset(mail).ItemId);
        Assert.Equal(definition.DailyRewards[0].Count, Asset(mail).Count);
    }

    private static MailAsset.Stackable Asset(MailView mail) =>
        Assert.IsType<MailAsset.Stackable>(Assert.Single(mail.Attachments).Asset);

    private static byte[] ReadEntryFrame(IReadOnlyList<string> frames, string key) =>
        Convert.FromHexString(Assert.Single(frames, frame => frame.Contains(key)).Split(' ')[2]);

    private static byte[] StateFrame(IReadOnlyList<byte[]> frames) => Assert.Single(frames, frame =>
        frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x049D);

    private static void CheckClaim(IReadOnlyList<byte[]> frames, int days, int clears, uint a, uint b, uint c)
    {
        var ack = Assert.Single(frames, frame => frame[0] == 1);
        Assert.Equal(0x04E9, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(1)));
        Assert.Equal(15, ack.Length);
        CheckState(StateFrame(frames), days, clears, a, b, c);
    }

    private static void CheckState(byte[] frame, int days, int clears, uint a, uint b, uint c)
    {
        Assert.Equal(52, frame.Length);
        using var reader = new BinaryReader(new MemoryStream(frame[15..]));
        Assert.Equal(2370u, reader.ReadUInt32());
        Assert.Equal(0, reader.ReadByte());
        Assert.Equal(days, reader.ReadInt32());
        Assert.Equal(a, reader.ReadUInt32());
        Assert.Equal(b, reader.ReadUInt32());
        Assert.Equal(c, reader.ReadUInt32());
        Assert.Equal(clears, reader.ReadInt32());
        Assert.Equal(new[] { 3, 4, 5 }, Enumerable.Range(0, 3).Select(_ => reader.ReadInt32()).ToArray());
    }

    internal sealed class FixtureRewards : IDailyAttendanceDefinitionSource
    {
        public ValueTask<DailyAttendanceDefinition> ReadAsync(CancellationToken ct) =>
            ValueTask.FromResult(new DailyAttendanceDefinition(
                Enumerable.Range(0, 28).Select(day => new AttendanceReward(day, 3, 1)).ToArray(),
                [new(5, 3033, 1), new(15, 3034, 1), new(20, 3035, 1)]));
    }

}
