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
public sealed class HugePumpkinNpcWireTests
{
    [PvfFact]
    public async Task Pumpkin_and_farmer_follow_activity_refresh_in_the_plaza()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["HugePumpkin:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        const int eventId = 2289;
        var revision = 0L;
        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change with { ExpectedRevision = revision },
                    "pumpkin-npc-wire-test", CharacterizationHost.Now, ct);
                revision = result.Entries.Single(x => x.EventId == eventId).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(eventId, revision), ct);
                return result;
            }));

        await ChangeAsync(new(eventId, revision, "configure", Title: "Pumpkin", ShortName: "Pumpkin",
            Description: "", StartNotice: "", EndNotice: "",
            StartsAt: CharacterizationHost.Now.AddDays(-1), EndsAt: CharacterizationHost.Now.AddDays(1)));

        var exp = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        var previousDay = server.Services.GetRequiredService<IDailyResetRuleService>().PeriodDay(CharacterizationHost.Now).AddDays(-1);
        using var player = await server.EnterWorldAsync("pumpkin", "pumpkin-npc", "PumpkinTest", ct,
            () => server.ExecuteSqlAsync($"""
                UPDATE characters SET level=86, exp={exp}, tutorial_completed=1, last_inn_town_id=2;
                INSERT INTO event_huge_pumpkin_daily_hits(season_id,period_day,character_id,remaining_hp)
                SELECT 'initial',{previousDay.DayNumber},character_id,1 FROM characters;
                """, ct));
        Assert.Empty(ReadPlacements(player.Frames));
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x01E8));

        await MoveAsync(2);
        var initial = ReadPlacements(player.Frames);
        Assert.Equal([(20108, 2), (20109, 2)], initial);
        await RefreshAsync("enable", [(20108, 2), (20108, 1), (20109, 2), (20109, 1)]);
        await RefreshAsync("disable", [(20108, 2), (20109, 2)]);
        await RefreshAsync("enable", [(20108, 2), (20108, 1), (20109, 2), (20109, 1)]);

        await player.SendAsync(0x0498, [], ct);
        var status = await player.ReadUntilAsync(frame => frame.Is(1, 0x0498), ct);
        Assert.Equal(13, status.Body.Length);
        Assert.Equal(1, status.Body[0]);
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(status.Body[5..]));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(status.Body[9..]));

        var beforeLeaving = player.Frames.Count();
        await MoveAsync(0);
        Assert.Empty(ReadPlacements(player.Frames.Skip(beforeLeaving)));
        var beforeReturning = player.Frames.Count();
        await MoveAsync(2);
        Assert.Equal([(20108, 2), (20108, 1), (20109, 2), (20109, 1)], ReadPlacements(player.Frames.Skip(beforeReturning)));

        async Task MoveAsync(byte area)
        {
            var body = new byte[15];
            body[0] = 2;
            body[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 200);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 210);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
        }

        async Task RefreshAsync(string action, (int Id, int Mode)[] expected)
        {
            var before = player.Frames.Count();
            await ChangeAsync(new(eventId, revision, action));
            var calendar = await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            Assert.Equal(action == "enable", calendar.Body.IndexOf("chn hit huge pumpkin/0/0"u8) >= 0);
            for (var i = 0; i < expected.Length; ++i)
                await player.ReadUntilAsync(frame => frame.Is(0, 0x027F), ct);
            await player.FenceAsync(ct);
            var refresh = player.Frames.Skip(before).ToArray();
            Assert.Equal(expected, ReadPlacements(refresh));
            if (action == "enable")
            {
                var buff = Assert.Single(refresh, frame => frame.Is(0, 0x01E8));
                Assert.Equal(1096, BinaryPrimitives.ReadInt32LittleEndian(buff.Body[1..]));
            }
            else
            {
                Assert.DoesNotContain(refresh, frame => frame.Is(0, 0x01E8));
                Assert.Contains(refresh, frame => frame.Is(0, 0x01E9)
                    && BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]) == 1096);
            }
        }
    }

    private static (int Id, int Mode)[] ReadPlacements(IEnumerable<WireFrame> frames)
    {
        var results = new List<(int, int)>();
        foreach (var frame in frames.Where(x => x.Is(0, 0x027F)))
        {
            Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
            var npc = Encoding.ASCII.GetString(frame.Body[5..]);
            if (npc == "[map]2 2[/map][npc]20108 `right` 680 210 0[/npc]") results.Add((20108, frame.Body[0]));
            if (npc == "[map]2 2[/map][npc]20109 `left` 800 210 0[/npc]") results.Add((20109, frame.Body[0]));
        }
        return results.ToArray();
    }
}
