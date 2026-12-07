using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class GrowthSupportPlacementWireTests
{
    [PvfFact]
    public async Task An_enabled_activity_places_the_capsule_at_entry_and_a_disabled_activity_does_not()
    {
        const int dungeon = 144;
        const int capsule = 54526;
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["GrowthSupport:PlacementTestDungeonId"] = dungeon.ToString() },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var runs = server.Services.GetRequiredService<IDungeonRunEntryDomainService>();
        var now = CharacterizationHost.Now;
        await ChangeAsync(new(2531, 0, "configure", "Growth Support", "Growth", "", "", "", now.AddDays(-1), now.AddDays(1)));
        await ChangeAsync(new(2531, 1, "enable"));

        using var active = await EnterAsync("CapsuleActive", "capsactive");
        Assert.Contains(capsule, PlacedObjects(active));
        Assert.False(CapsuleIn(active).IsConsumed);

        var layout = RunOf(active).Layout;
        var start = layout.StartCell;
        var next = layout.Cells.Keys.First(cell => cell != layout.BossCell && layout.CanTraverse(start, cell));
        await LoadAsync(active);
        await MoveAsync(active, next);
        Assert.DoesNotContain(capsule, PlacedObjects(active));
        await MoveAsync(active, start);
        Assert.Contains(capsule, PlacedObjects(active));

        await ChangeAsync(new(2531, 2, "disable"));
        Assert.False(CapsuleIn(active).IsConsumed);
        var death = new byte[62];
        BinaryPrimitives.WriteInt32LittleEndian(death, capsule);
        BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), active.WireUserId);
        death[29] = 1;
        await active.SendAsync(0x0027, death, ct);
        await active.FenceAsync(ct);
        Assert.True(CapsuleIn(active).IsConsumed);
        var revision = RunOf(active).CurrentCellState.Revision;
        await active.SendAsync(0x0027, death, ct);
        await active.FenceAsync(ct);
        Assert.Equal(revision, RunOf(active).CurrentCellState.Revision);
        await MoveAsync(active, next);
        await MoveAsync(active, start);
        Assert.DoesNotContain(capsule, PlacedObjects(active));

        using var inactive = await EnterAsync("CapsuleOff", "capsoff");
        Assert.DoesNotContain(capsule, PlacedObjects(inactive));
        Assert.DoesNotContain(RunOf(inactive).CurrentCellState.Objects, obj => obj.Object.Code == capsule);

        DungeonRunState RunOf(WireClient client) => runs.Find(new CharacterId(client.WireUserId))!;
        DungeonCellObjectState CapsuleIn(WireClient client) =>
            Assert.Single(RunOf(client).CurrentCellState.Objects, obj => obj.Object.Code == capsule);

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => manager.ChangeAsync(change, "placement-wire", now, ct)));

        async Task<WireClient> EnterAsync(string name, string login)
        {
            var player = await server.EnterWorldAsync(name, login, name, ct, () => server.ExecuteSqlAsync($"""
                UPDATE characters SET tutorial_completed=1 WHERE name='{name}';
                INSERT INTO character_invisible_flags(character_id, slot_index, flag_value)
                SELECT character_id, 1776, 1 FROM characters WHERE name='{name}';
                """, ct));
            await player.MoveToSharedAreaAsync(ct);
            await OpenDungeonListAsync(player, player, ct);
            await EnterDungeonAsync(player, player, dungeon, frame => frame.Is(0, 0x001D), ct);
            return player;
        }

        async Task LoadAsync(WireClient player)
        {
            await player.SendAsync(0x0025, new byte[8], ct);
            await player.FenceAsync(ct);
        }

        async Task MoveAsync(WireClient player, MazeCell destination)
        {
            var body = new byte[52];
            body[0] = destination.X;
            body[1] = destination.Y;
            await player.SendAsync(0x002D, body, ct);
            await player.FenceAsync(ct);
            Assert.Equal(destination, RunOf(player).CurrentCell);
            await LoadAsync(player);
        }
    }

    private static IReadOnlyList<int> PlacedObjects(WireClient player)
    {
        var body = player.Frames.Last(frame => frame.Is(0, 0x001D)).Body;
        const int actorCountAt = 18;
        var dropCountAt = actorCountAt + 1 + body[actorCountAt] * 21;
        var presenceAt = dropCountAt + 1 + body[dropCountAt] * 19 + 1; // skip abyss fog
        if (body[presenceAt] == 0) return [];
        var count = body[presenceAt + 1];
        var codes = new int[count];
        for (var index = 0; index < count; index++)
            codes[index] = BinaryPrimitives.ReadInt32LittleEndian(body[(presenceAt + 2 + index * 20 + 8)..]);
        return codes;
    }
}
