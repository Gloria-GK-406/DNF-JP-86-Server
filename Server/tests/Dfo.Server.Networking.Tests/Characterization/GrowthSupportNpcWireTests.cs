using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class GrowthSupportNpcWireTests
{
    [PvfFact]
    public async Task Guide_follows_event_refresh_and_area_arrival_without_duplicate_placements()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["GrowthSupport:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        const int eventId = 2531;
        var revision = 0L;

        await ChangeAsync(new(eventId, revision, "configure", "Growth Support", "Growth",
            "Reach the milestone to receive mail.", "", "", CharacterizationHost.Now.AddDays(-1),
            CharacterizationHost.Now.AddDays(1)));
        using var player = await server.EnterWorldAsync("growth", "growth-npc", "GrowthTest", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1,last_inn_town_id=2;", ct));
        Assert.Empty(GuideModes(player.Frames));

        await AssertModesAsync(MoveAsync(2), 2);
        await AssertModesAsync(RefreshAsync("enable"), 2, 1);
        await AssertModesAsync(RefreshAsync("disable"), 2);
        Assert.Empty(await MoveAsync(0));
        Assert.Empty(await RefreshAsync("enable"));
        await AssertModesAsync(MoveAsync(2), 2, 1);

        async Task ChangeAsync(EventChange change)
        {
            await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change, "growth-npc-wire-test", CharacterizationHost.Now, ct);
                revision = result.Entries.Single(row => row.EventId == eventId).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(eventId, revision), ct);
                return result;
            }));
        }

        async Task<int[]> MoveAsync(byte area)
        {
            var before = player.Frames.Count();
            var body = new byte[15];
            body[0] = 2;
            body[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 200);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 210);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
            return GuideModes(player.Frames.Skip(before));
        }

        async Task<int[]> RefreshAsync(string action)
        {
            var before = player.Frames.Count();
            await ChangeAsync(new(eventId, revision, action));
            var calendar = await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            Assert.Equal(action == "enable", calendar.Body.IndexOf("Growth Support"u8) >= 0);
            await player.FenceAsync(ct);
            return GuideModes(player.Frames.Skip(before));
        }
    }

    private static async Task AssertModesAsync(Task<int[]> pending, params int[] expected)
    {
        var actual = await pending;
        Assert.Equal(expected, actual);
    }

    private static int[] GuideModes(IEnumerable<WireFrame> frames) => frames
        .Where(frame => frame.Is(0, 0x027F)
            && Encoding.ASCII.GetString(frame.Body[5..]) == "[map]2 2[/map][npc]20076 `left` 780 210 0[/npc]")
        .Select(frame => (int)frame.Body[0]).ToArray();
}
