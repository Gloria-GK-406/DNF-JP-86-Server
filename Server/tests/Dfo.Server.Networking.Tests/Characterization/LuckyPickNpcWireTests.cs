using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class LuckyPickNpcWireTests
{
    [PvfFact]
    public async Task Static_gate_avoids_duplicate_and_plaza_tracks_activation()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = DateTimeOffset.UtcNow;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["LuckyPick:EnableTownNpc"] = "true" },
        }, ct);
        var towns = server.Services.GetRequiredService<Dfo.Server.Abstractions.Content.ITownDefinitionSource>();
        var area = (await towns.GetAsync(2, ct))!.AreaAt(0)!;
        var path = area.MapPath.Replace('\\', '/');
        var names = new[] { path, path.Insert(path.LastIndexOf('/') + 1, "(r)"), path.Insert(path.LastIndexOf('/') + 1, "(f)") };
        Assert.DoesNotContain(3017, await towns.GetNpcIdsAsync(path, ct));
        Assert.Contains(3017, await towns.GetNpcIdsAsync(names[1], ct));
        Assert.DoesNotContain(3017, await towns.GetNpcIdsAsync(names[2], ct));
        var plaza = (await towns.GetAsync(2, ct))!.AreaAt(2)!;
        Assert.DoesNotContain(3017, await towns.GetNpcIdsAsync(plaza.MapPath, ct));
        Assert.Equal(Dfo.Server.Abstractions.Content.TownAreaKind.Gate, area.Kind);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
        long revision = 0;
        Task SetAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var result = await events.ChangeAsync(change, "pick-npc-test", now, ct);
            revision = result.Entries.Single(entry => entry.EventId == 129).Revision;
            await domainEvents.EnqueueAsync(new ManagedEventConfigurationChanged(129, revision), ct);
        }));
        await SetAsync(new(129, revision, "configure", "Lucky Pick NPC", "Lucky Pick NPC", "", "", "", now.AddDays(-1), now.AddDays(1)));
        using var player = await server.EnterWorldAsync("pick-npc", "pick-npc", "PickNpc", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=30,exp=50000000,tutorial_completed=1;", ct));

        await MoveAsync(0);
        Assert.DoesNotContain(player.Frames, IsPickNpc);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x006C) && ContainsEvent(frame));
        await RefreshAsync("enable", []);
        await RefreshAsync("disable", []);
        var before = player.Frames.Count();
        await MoveAsync(2);
        Assert.Equal(new byte[] { 2 }, Modes(before));
        await RefreshAsync("enable", [2, 1]);
        await RefreshAsync("disable", [2]);
        await RefreshAsync("enable", [2, 1]);
        before = player.Frames.Count();
        await MoveAsync(0);
        Assert.Empty(Modes(before));
        before = player.Frames.Count();
        await MoveAsync(2);
        Assert.Equal(new byte[] { 2, 1 }, Modes(before));

        byte[] Modes(int before) => player.Frames.Skip(before).Where(IsPickNpc).Select(frame => frame.Body[0]).ToArray();

        async Task MoveAsync(byte areaId)
        {
            var body = new byte[15];
            body[0] = 2;
            body[1] = areaId;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 450);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 230);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
        }

        async Task RefreshAsync(string action, byte[] expected)
        {
            var before = player.Frames.Count();
            await SetAsync(new(129, revision, action));
            var calendar = await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            Assert.Equal(action == "enable", ContainsEvent(calendar));
            await player.FenceAsync(ct);
            Assert.Equal(expected, Modes(before));
        }

        static bool ContainsEvent(WireFrame frame) => frame.Body.IndexOf("Lucky Pick NPC"u8) >= 0;
    }

    private static bool IsPickNpc(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
        && frame.Body[5..].IndexOf("[map]2 2[/map][npc]3017 "u8) == 0;

}
