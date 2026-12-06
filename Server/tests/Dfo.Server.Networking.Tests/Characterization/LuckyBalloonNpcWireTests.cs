using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class LuckyBalloonNpcWireTests
{
    [PvfTheory]
    [InlineData(2, 0)]
    [InlineData(14, 3)]
    public async Task Seria_room_removes_and_shows_the_balloon_npc_with_the_activity(int townId, int areaId)
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["LuckyBalloon:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var facts = server.Services.GetRequiredService<IEventService>();
        const int eventId = 2356;
        var revision = 0L;

        await ChangeAsync(new(eventId, revision, "configure", Title: "Lucky Balloon", ShortName: "Balloon",
            Description: "", StartNotice: "", EndNotice: "", StartsAt: CharacterizationHost.Now.AddDays(-1),
            EndsAt: CharacterizationHost.Now.AddDays(1)));
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("lucky-balloon", "balloon-wire", "BalloonTest", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={experience}, tutorial_completed=1, last_inn_town_id={townId}", ct));
        await player.FenceAsync(ct);
        Assert.Equal(new byte[] { 2 }, Operations(player.Frames));
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x049D));

        await RefreshAsync("enable", [2, 1]);
        await RefreshAsync("disable", [2]);
        await RefreshAsync("enable", [2, 1]);

        Task ChangeAsync(EventChange change) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change, "balloon-wire-test", CharacterizationHost.Now, ct);
                revision = result.Entries.Single(entry => entry.EventId == eventId).Revision;
                await facts.EnqueueAsync(new ManagedEventConfigurationChanged(eventId, revision), ct);
                return result;
            }));

        async Task RefreshAsync(string action, byte[] expected)
        {
            var before = player.Frames.Count();
            await ChangeAsync(new(eventId, revision, action));
            await player.ReadUntilAsync(frame => IsPlacement(frame) && frame.Body[0] == expected[^1], ct);
            await player.FenceAsync(ct);
            var refresh = player.Frames.Skip(before).ToArray();
            Assert.Equal(expected, Operations(refresh));
            Assert.Equal(action == "enable", refresh.Any(frame => frame.Is(0, 0x049D)));
        }

        bool IsPlacement(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length >= 5
            && Encoding.ASCII.GetString(frame.Body[5..]) == $"[map]{townId} {areaId}[/map][npc]20175 `left` 710 300 0[/npc]";

        byte[] Operations(IEnumerable<WireFrame> frames) => frames.Where(IsPlacement).Select(frame =>
        {
            Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
            return frame.Body[0];
        }).ToArray();
    }
}
