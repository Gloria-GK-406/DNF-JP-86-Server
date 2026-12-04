using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class RoundTableNpcWireTests
{
    private const int RoundTableEventId = 10001;
    private const string Merlin = "[map]2 0[/map][npc]20158 `left` 582 160 0[/npc]";
    private const string Monie = "[map]2 0[/map][npc]20180 `left` 610 285 0[/npc]";

    [PvfFact]
    public async Task Merlin_follows_round_table_state_without_refreshing_Monie_or_other_areas()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?>
            {
                ["MoroLaboratory:EnableTownNpc"] = "true",
                ["RoundTable:EnableTownNpc"] = "true",
            },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        var revision = 0L;
        Task ChangeAsync(EventChange change) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change with { ExpectedRevision = revision },
                    "merlin-wire-test", CharacterizationHost.Now, ct);
                revision = result.Entries.Single(entry => entry.EventId == RoundTableEventId).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(RoundTableEventId, revision), ct);
                return result;
            }));

        Task SetAsync(string action) => ChangeAsync(new(RoundTableEventId, revision, action));
        await ChangeAsync(new(RoundTableEventId, revision, "configure", Title: "Round Table", ShortName: "Round Table",
            Description: "", StartNotice: "", EndNotice: "",
            StartsAt: CharacterizationHost.Now.AddDays(-1), EndsAt: CharacterizationHost.Now.AddDays(1)));
        await SetAsync("enable");
        // Select an existing inn and skip the new character tutorial in this test's private database.
        using var player = await server.EnterWorldAsync("merlin", "round-table-npc", "MerlinTest", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=50, tutorial_completed=1, last_inn_town_id=2", ct));
        Assert.Equal([(2, Monie), (2, Merlin), (1, Merlin)], NpcFrames(player.Frames));

        var before = player.Frames.Count();
        await SetAsync("disable");
        await player.ReadUntilAsync(IsNpcFrame, ct);
        await player.FenceAsync(ct);
        Assert.Equal([(2, Merlin)], NpcFrames(player.Frames.Skip(before)));

        before = player.Frames.Count();
        await SetAsync("enable");
        await player.ReadUntilAsync(frame => IsNpcFrame(frame) && frame.Body[0] == 1, ct);
        await player.FenceAsync(ct);
        Assert.Equal([(2, Merlin), (1, Merlin)], NpcFrames(player.Frames.Skip(before)));

        before = player.Frames.Count();
        await MoveAsync(102, 1150, 204);
        await player.FenceAsync(ct);
        Assert.Empty(NpcFrames(player.Frames.Skip(before)));
        await SetAsync("disable");
        await player.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
        await player.FenceAsync(ct);
        Assert.Empty(NpcFrames(player.Frames.Skip(before)));

        before = player.Frames.Count();
        await MoveAsync(2, 450, 230);
        await player.ReadUntilAsync(frame => IsNpcFrame(frame) && ReadNpc(frame).Definition == Merlin, ct);
        await player.FenceAsync(ct);
        Assert.Equal([(2, Monie), (2, Merlin)], NpcFrames(player.Frames.Skip(before)));

        async Task MoveAsync(byte area, short x, short y)
        {
            var body = new byte[16];
            body[0] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), x);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), y);
            await player.SendAsync(0x0024, body, ct);
        }
    }

    private static bool IsNpcFrame(WireFrame frame) => frame.Is(0, 0x027F);

    private static (int Operation, string Definition)[] NpcFrames(IEnumerable<WireFrame> frames) =>
        frames.Where(IsNpcFrame).Select(ReadNpc).ToArray();

    private static (int Operation, string Definition) ReadNpc(WireFrame frame)
    {
        Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
        return (frame.Body[0], Encoding.ASCII.GetString(frame.Body[5..]));
    }
}
