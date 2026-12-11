using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class HotTimeActivityTests
{
    private const int Id = 509;
    private const string Type = "hot-time";

    [Fact]
    public async Task Native_display_requires_matching_content_and_tracks_entry_stage_cap_and_disable()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            ManagedEventBaselineHost.RegisterEmptyDungeonCells(services);
            services.RemoveAll<IHotTimeNativeContentSource>();
            services.AddSingleton<IHotTimeNativeContentSource, NativeLabContent>();
        });
        await server.SeedPlayerAsync();
        var change = new EventChange(Id, 0, "configure", "疲劳燃烧", "热时", "本期测试说明", "", "",
            server.Now.AddMinutes(-1), server.Now.AddHours(1), Parameters(7));
        await Change(change);
        using (var unmatched = await server.ChangeAsGmAsync(new(Id, 1, "enable")))
            Assert.Equal(HttpStatusCode.BadRequest, unmatched.StatusCode);
        await Change(change with { ExpectedRevision = 1, Parameters = Parameters(6) });
        await Change(new(Id, 2, "enable"));
        await server.SelectCharacterAsync();
        AssertNative(true, 0);
        var description = server.SelectedMessages.OfType<EventInformationMessage>().Single().Information
            .Single(info => info.EventId == Id).Description;
        Assert.Contains("屏幕底部疲劳条", description);
        Assert.Contains("本段离下一阶段还差 X 点", description);
        Assert.Contains("累计超过 6 点", description);
        Assert.Contains("第 5 段（累计 5 点） 通关经验 +20%", description);
        Assert.DoesNotContain("四维", description);
        Assert.Contains("本期测试说明", description);

        await server.EnterFatigueRewardDungeonAsync(consumes: true);
        Assert.Equal((ushort)1, (await server.ReadHotTimeFatigueAsync()).NativeBurnProgress);
        await server.SpendForHotTimeAsync(5);
        Assert.Equal(5, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal((ushort)6, (await server.ReadHotTimeFatigueAsync()).NativeBurnProgress);
        await server.SpendForHotTimeAsync(2);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal((ushort)7, (await server.ReadHotTimeFatigueAsync()).NativeBurnProgress);

        await Change(new(Id, 3, "disable"));
        AssertNative(false, 0);
        await Change(new(Id, 4, "enable"));
        AssertNative(true, 7);
        await server.ReconcileAsync(Type, server.Now.AddHours(2));
        AssertNative(false, 0);

        void AssertNative(bool displayed, ushort consumed)
        {
            var calendar = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
            Assert.Equal(displayed, calendar.Information.Any(info => info.EventId == 15 && !info.HasDetail));
            var fatigue = Assert.Single(server.SelectedFrames, frame => IsNoti(frame, 0x0024));
            Assert.Equal(consumed, BinaryPrimitives.ReadUInt16LittleEndian(fatigue.AsSpan(15 + 8)));
        }

        async Task Change(EventChange update)
        {
            using var response = await server.ChangeAsGmAsync(update);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }

        static JsonElement Parameters(int limit) => JsonSerializer.SerializeToElement(new
        {
            limit, nativeProgress = true,
            stages = Enumerable.Range(1, 5).Select(threshold => new { threshold, experiencePercent = 20, restore = 0 }),
        });
    }

    [Fact]
    public async Task A_scheduled_season_pays_each_stage_once_and_projects_clear_experience_and_buffs()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            services.RemoveAll<IExperienceCalculationDomainService>();
            services.RemoveAll<IGameplayBenefitSource<DungeonExperienceBenefitContext>>();
            services.AddSingleton<IExperienceCalculationDomainService, ExperienceCalculationDomainService>();
            services.AddSingleton<IExperienceValuationDomainService, FixedExperience>();
            services.AddSingleton<IGameplayBenefitSource<DungeonExperienceBenefitContext>, Dfo.Server.Application.Events.Features.HotTime.HotTimeExperienceBenefits>();
            services.AddSingleton(TestRequired.Absent<IGuildMonthlyContributionDomainService>((method, _) =>
                method.Name == nameof(IGuildMonthlyContributionDomainService.RecordClearAsync) ? ValueTask.CompletedTask : null));
        });
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        var start = server.Now.AddMinutes(10);
        var end = start.AddHours(2);
        var settings = JsonSerializer.SerializeToElement(new
        {
            limit = 390, attributeBuffs = true,
            stages = new[]
            {
                new { threshold = 9, experiencePercent = 20, restore = 0 },
                new { threshold = 25, experiencePercent = 50, restore = 0 },
                new { threshold = 65, experiencePercent = 75, restore = 0 },
                new { threshold = 121, experiencePercent = 100, restore = 44 },
                new { threshold = 211, experiencePercent = 100, restore = 112 },
            },
        });
        var configure = new EventChange(Id, 0, "configure", "疲劳燃烧", "热时", "", "", "", start, end, settings);
        using (var bad = await server.ChangeAsGmAsync(configure with { Parameters = JsonSerializer.SerializeToElement(new { limit = 1 }) }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        await Change(configure);
        await Change(new(Id, 1, "enable"));
        Assert.Equal("scheduled", (await server.ReadAsync(Type)).Status);
        await server.SpendForHotTimeAsync(1);
        Assert.Null(await server.ReadHotTimeProgressAsync());
        await server.ReconcileAsync(Type, start);
        Assert.Equal("active", (await server.ReadAsync(Type)).Status);
        var description = server.SelectedMessages.OfType<EventInformationMessage>().Single().Information
            .Single(info => info.EventId == Id).Description;
        Assert.Contains("第 5 段（累计 211 点） 通关经验 +100%，四维 +100，技能等级 +2，技能冷却 −30%，达到时恢复 112 点疲劳",
            description);

        await server.SpendForHotTimeAsync(8);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        await server.SpendForHotTimeAsync(1);
        Assert.Equal((1, 20), Stage(await server.ReadHotTimeAsync()));
        await server.SpendForHotTimeAsync(16);
        Assert.Equal((2, 50), Stage(await server.ReadHotTimeAsync()));
        await server.SpendForHotTimeAsync(40);
        Assert.Equal((3, 75), Stage(await server.ReadHotTimeAsync()));
        await server.SpendForHotTimeAsync(55);
        var before = await server.ReadHotTimeFatigueAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => server.SpendForHotTimeAsync(1, rollBack: true));
        Assert.Equal(before, await server.ReadHotTimeFatigueAsync());
        Assert.Equal(120, (await server.ReadHotTimeProgressAsync())!.Consumed);
        await Task.WhenAll(server.SpendForHotTimeAsync(1), server.SpendForHotTimeAsync(1));
        Assert.Equal((4, 100), Stage(await server.ReadHotTimeAsync()));
        Assert.Equal(before.Used + 2 - 44, (await server.ReadHotTimeFatigueAsync()).Used);

        // A normal refill creates room for the fifth threshold while the cumulative counter stays put.
        await server.RefundHotTimeFatigueAsync(30);
        await server.SpendForHotTimeAsync(89);
        Assert.Equal((5, 100), Stage(await server.ReadHotTimeAsync()));
        Assert.Equal(26, (await server.ReadHotTimeFatigueAsync()).Used);
        Assert.Equal(212, (await server.ReadHotTimeFatigueAsync()).ConsumedToday);
        await server.ConnectPlayerAsync();
        Assert.Equal((5, 100), Stage(await server.ReadHotTimeAsync()));

        await server.RunClearCommandAsync(consumesFatigue: true);
        var clear = Assert.Single(server.SelectedFrames, frame => IsNoti(frame, 0x0023));
        Assert.Equal(100u, BinaryPrimitives.ReadUInt32LittleEndian(clear.AsSpan(15 + 17 + 10 * 4)));
        using (var frozen = await server.ChangeAsGmAsync(configure with { ExpectedRevision = 2 }))
            Assert.Equal(HttpStatusCode.BadRequest, frozen.StatusCode);
        await Change(new(Id, 2, "disable"));
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(5, server.SelectedFrames.Count(frame => IsNoti(frame, 0x01E9)));
        await Change(new(Id, 3, "enable"));
        Assert.Equal((5, 100), Stage(await server.ReadHotTimeAsync()));
        var added = Assert.Single(server.SelectedFrames, frame => IsNoti(frame, 0x01E8));
        Assert.Equal(29055, BinaryPrimitives.ReadInt32LittleEndian(added.AsSpan(16)));
        Assert.Equal([29051, 29052, 29053, 29054], server.SelectedFrames
            .Where(frame => IsNoti(frame, 0x01E9)).Select(frame => BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16))));

        await server.ReconcileAsync(Type, end);
        Assert.Equal("expired", (await server.ReadAsync(Type)).Status);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(5, server.SelectedFrames.Count(frame => IsNoti(frame, 0x01E9)));
        Assert.Equal(211, (await server.ReadHotTimeProgressAsync())!.Consumed);

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }

    [Fact]
    public async Task The_cap_is_inclusive_and_the_game_day_and_new_season_reset_progress()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        var local = server.Now.ToOffset(IDailyResetRuleService.BusinessOffset);
        server.Now = new DateTimeOffset(local.Date.AddHours(5).AddMinutes(59), local.Offset);
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        var settings = JsonSerializer.SerializeToElement(new
        {
            limit = 6,
            stages = Enumerable.Range(1, 5).Select(threshold => new
            { threshold, experiencePercent = 20, restore = 0 }),
        });
        var configure = new EventChange(Id, 0, "configure", "疲劳燃烧", "热时", "", "", "",
            server.Now.AddHours(-1), server.Now.AddDays(3), settings);
        await Change(configure);
        await Change(new(Id, 1, "enable"));
        await server.SpendForHotTimeAsync(6);
        Assert.Equal(5, (await server.ReadHotTimeAsync()).Stage);
        await server.SpendForHotTimeAsync(2);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(7, (await server.ReadHotTimeProgressAsync())!.Consumed);
        Assert.DoesNotContain(server.SelectedFrames, frame => IsNoti(frame, 0x01E8) || IsNoti(frame, 0x01E9));

        server.Now = server.Now.AddMinutes(2);
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        await server.SpendForHotTimeAsync(1);
        Assert.Equal(1, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(1, (await server.ReadHotTimeFatigueAsync()).ConsumedToday);
        await Change(configure with { Action = "new-season", ExpectedRevision = 2 });
        await Change(new(Id, 3, "enable"));
        Assert.Equal(0, (await server.ReadHotTimeAsync()).Stage);
        await server.SpendForHotTimeAsync(2);
        Assert.Equal(2, (await server.ReadHotTimeAsync()).Stage);
        Assert.Equal(3, (await server.ReadHotTimeFatigueAsync()).ConsumedToday);

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }

    private static (int, int) Stage(HotTimePlayerState state) => (state.Stage, state.ExperiencePercent);
    private static bool IsNoti(byte[] frame, ushort type) =>
        frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

    private sealed class NativeLabContent : IHotTimeNativeContentSource
    {
        public bool Matches(IReadOnlyList<int> thresholds, IReadOnlyList<int> experiencePercents, int limit) =>
            limit == 6 && thresholds.SequenceEqual([1, 2, 3, 4, 5]) && experiencePercents.All(percent => percent == 20);
    }

    private sealed class FixedExperience : IExperienceValuationDomainService
    {
        public uint WorthOfKill(in KillCircumstances kill) => 0;
        public ClearExperienceWorth WorthOfClear(in ClearCircumstances clear) => new(100, 0);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal Task<bool> SpendForHotTimeAsync(ushort points, bool rollBack = false) => WriteAsync(async () =>
    {
        await Get<ICharacterFatigueDomainService>().SpendBatchAsync(
            [new CharacterFatigueCharge(Session.CharacterId, points) { InOrdinaryDungeon = true }], default);
        if (rollBack) throw new InvalidOperationException("Rollback the activity and debit together.");
        return true;
    });

    internal Task<bool> RefundHotTimeFatigueAsync(ushort points) => WriteAsync(async () =>
    {
        await Get<ICharacterFatigueDomainService>().RefundAsync(Session.CharacterId, points, default);
        return true;
    });

    internal ValueTask<CharacterFatigueBalance> ReadHotTimeFatigueAsync() =>
        Get<ICharacterFatigueDomainService>().BalanceOfAsync(Session.CharacterId, default);

    internal ValueTask<HotTimeProgress?> ReadHotTimeProgressAsync() =>
        Get<IHotTimeProgressStore>().ReadAsync(Session.CharacterId, default);

    internal ValueTask<HotTimePlayerState> ReadHotTimeAsync() =>
        Get<IHotTimePlayerDomainService>().ReadAsync(Session.CharacterId, Now, default);
}
