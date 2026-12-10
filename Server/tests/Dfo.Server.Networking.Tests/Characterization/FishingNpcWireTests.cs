using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class FishingNpcWireTests
{
    [PvfFact]
    public async Task Pond_and_its_client_visibility_flag_follow_the_managed_activity()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = DateTimeOffset.UtcNow;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["Fishing:EnableTownNpc"] = "true" },
        }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
        const int eventId = 60095;
        long revision = 0;
        Task SetAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var result = await events.ChangeAsync(change, "fishing-npc-test", now, ct);
            revision = result.Entries.Single(entry => entry.EventId == eventId).Revision;
            await domainEvents.EnqueueAsync(new ManagedEventConfigurationChanged(eventId, revision), ct);
        }));
        await SetAsync(new(eventId, revision, "configure", "Fishing", "Fishing", "", "", "", now.AddDays(-1), now.AddDays(1)));
        using var player = await server.EnterWorldAsync("fish-npc", "fish-npc", "FishNpc", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=30,exp=50000000,tutorial_completed=1;", ct));

        await MoveAsync(2);
        Assert.Equal(new byte[] { 2 }, Modes(0));
        await RefreshAsync("enable", [2, 1]);
        await RefreshAsync("disable", [2]);
        await RefreshAsync("enable", [2, 1]);
        var before = player.Frames.Count();
        await MoveAsync(0);
        Assert.Empty(Modes(before));
        before = player.Frames.Count();
        await MoveAsync(2);
        Assert.Equal(new byte[] { 2, 1 }, Modes(before));

        byte[] Modes(int start) => player.Frames.Skip(start).Where(frame => frame.Is(0, 0x027F)
            && frame.Body.Length > 5 && frame.Body[5..].StartsWith("[map]2 2[/map][npc]20205 "u8))
            .Select(frame => frame.Body[0]).ToArray();

        async Task MoveAsync(byte area)
        {
            var body = new byte[15];
            body[0] = 2;
            body[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 450);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 230);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
        }

        async Task RefreshAsync(string action, byte[] expected)
        {
            var start = player.Frames.Count();
            await SetAsync(new(eventId, revision, action));
            var calendar = await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            Assert.Equal(action == "enable", calendar.Body.IndexOf(new byte[] { 0x6B, 0x08, 0, 0, 0, 0 }) >= 0);
            await player.FenceAsync(ct);
            Assert.Equal(expected, Modes(start));
        }
    }
}
