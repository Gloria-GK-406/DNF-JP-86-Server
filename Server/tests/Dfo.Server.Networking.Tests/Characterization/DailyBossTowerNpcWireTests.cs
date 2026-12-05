using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class DailyBossTowerNpcWireTests
{
    private const int EventId = 2295;
    private const string Placement = "[map]2 9[/map][npc]20117 `left` 530 182 0[/npc]";

    [PvfFact]
    public async Task Activity_Crea_refreshes_in_the_death_tower_area_on_open_close_and_reentry()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["DailyBossTower:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        var now = CharacterizationHost.Now;
        var revision = 0L;
        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change with { ExpectedRevision = revision }, "daily-boss-tower-wire", now, ct);
                revision = result.Entries.Single(entry => entry.EventId == EventId).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(EventId, revision), ct);
                return result;
            }));

        await ChangeAsync(new(EventId, 0, "configure", "Daily Boss Tower", "Daily Tower", "", "", "",
            now.AddDays(-1), now.AddDays(1)));
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(65);
        using var player = await server.EnterWorldAsync("crea", "boss-tower-npc", "CreaTest", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=65, exp={experience}, tutorial_completed=1, last_inn_town_id=2", ct));
        Assert.DoesNotContain(player.Frames, IsPlacement);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x0434));

        async Task EnterAreaAsync(byte area, byte[] operations)
        {
            var before = player.Frames.Count();
            await player.SendAsync(0x0024, [2, area, 0x12, 0x02, 182, 0], ct);
            if (operations.Length > 0)
                await player.ReadUntilAsync(frame => IsPlacement(frame) && frame.Body[0] == operations[^1], ct);
            await player.FenceAsync(ct);
            Assert.Equal(operations, player.Frames.Skip(before).Where(IsPlacement).Select(frame => frame.Body[0]));
        }

        async Task RefreshAsync(string action, byte[] operations)
        {
            var before = player.Frames.Count();
            await ChangeAsync(new(EventId, 0, action));
            await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            await player.ReadUntilAsync(frame => IsPlacement(frame) && frame.Body[0] == operations[^1], ct);
            await player.FenceAsync(ct);
            var frames = player.Frames.Skip(before).ToArray();
            Assert.Equal(operations, frames.Where(IsPlacement).Select(frame => frame.Body[0]));
            if (action == "enable")
                AssertProgress(Assert.Single(frames, frame => frame.Is(0, 0x0434)), 0, 0);
            else
                Assert.DoesNotContain(frames, frame => frame.Is(0, 0x0434));
        }

        await EnterAreaAsync(9, [2]);
        await RefreshAsync("enable", [2, 1]);
        await RefreshAsync("disable", [2]);
        await RefreshAsync("enable", [2, 1]);
        await EnterAreaAsync(0, []);
        await EnterAreaAsync(9, [2, 1]);

        var day = server.Services.GetRequiredService<IDailyResetRuleService>().PeriodDay(now);
        var period = FormattableString.Invariant($"{day:yyyy-MM-dd}");
        await server.ExecuteSqlAsync($"""
            INSERT INTO character_daily_counters(character_id,counter_key,period,value)
            SELECT character_id,'daily-boss-tower.recommended-clears:{period}','{period}',5 FROM characters
            UNION ALL
            SELECT character_id,'daily-boss-tower.page-clears:{period}','{period}',5 FROM characters
            """, ct);

        async Task ClaimAsync(byte tier, bool succeeds, int flags)
        {
            var before = player.Frames.Count();
            var body = new byte[18];
            body[14] = tier;
            await player.SendAsync(0x04AE, body, ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, 0x04AE), ct);
            Assert.Equal(succeeds ? new byte[] { 1, 0, 0, 0, 0 } : new byte[] { 0, 0 }, reply.Body.ToArray());
            AssertProgress(await player.ReadUntilAsync(frame => frame.Is(0, 0x0434), ct), 10, flags);
            var frames = player.Frames.Skip(before).ToArray();
            Assert.Equal(succeeds, frames.Any(frame => frame.Is(0, 0x000D)));
            if (succeeds)
            {
                var notice = Assert.Single(frames, frame => frame.Is(0, 0x01F7));
                Assert.Equal(2, notice.Body[0]);
                Assert.Equal(notice.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(notice.Body[1..]));
                Assert.Equal("已领取 1 张领主之塔邀请函，已放入背包。", Encoding.UTF8.GetString(notice.Body[5..]));
            }
            else
                Assert.DoesNotContain(frames, frame => frame.Is(0, 0x01F7));
        }

        await ClaimAsync(0, false, 1);
        await ClaimAsync(1, true, 3);
        await ClaimAsync(1, false, 3);
    }

    private static void AssertProgress(WireFrame frame, int clears, int flags)
    {
        Assert.Equal(24, frame.Body.Length);
        Assert.Equal(EventId, BinaryPrimitives.ReadInt32LittleEndian(frame.Body));
        Assert.Equal(clears, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[4..]));
        Assert.Equal(flags, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[8..]));
        Assert.Equal(new byte[12], frame.Body[12..].ToArray());
    }

    private static bool IsPlacement(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
        && BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]) == frame.Body.Length - 5
        && Encoding.ASCII.GetString(frame.Body[5..]) == Placement;
}
