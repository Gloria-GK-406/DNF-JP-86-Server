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
    public async Task Only_a_character_carrying_the_rescue_quest_gets_a_capsule_in_the_first_room()
    {
        const int dungeon = 144;
        const int capsule = 54526;
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?>
            {
                ["GrowthSupport:PlacementTestDungeonId"] = dungeon.ToString(),
                ["GrowthSupport:EnableTownNpc"] = "true",
            },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var runs = server.Services.GetRequiredService<IDungeonRunEntryDomainService>();
        var now = CharacterizationHost.Now;
        await ChangeAsync(new(2531, 0, "configure", "Growth Support", "Growth", "", "", "", now.AddDays(-1), now.AddDays(1)));
        await ChangeAsync(new(2531, 1, "enable"));

        using var unaccepted = await EnterAsync("CapsuleNoQuest", "capsnoquest");
        Assert.DoesNotContain(capsule, PlacedObjects(unaccepted));
        using var active = await EnterAsync("CapsuleActive", "capsactive", accept: true);
        Assert.Contains(capsule, PlacedObjects(active));
        Assert.False(CapsuleIn(active).IsConsumed);
        Assert.Equal(1L, await QuestRemainingAsync(active));

        var layout = RunOf(active).Layout;
        var start = layout.StartCell;
        var next = layout.Cells.Keys.First(cell => cell != layout.BossCell && layout.CanTraverse(start, cell));
        Assert.Equal(1u, await ReportRescueAsync(active)); // The first room has yet to load.
        await LoadAsync(active);
        await MoveAsync(active, next);
        Assert.DoesNotContain(capsule, PlacedObjects(active));
        Assert.Equal(1u, await ReportRescueAsync(active));
        await MoveAsync(active, start);
        Assert.Contains(capsule, PlacedObjects(active));

        await ChangeAsync(new(2531, 2, "disable"));
        Assert.False(CapsuleIn(active).IsConsumed);
        Assert.Equal(1u, await ReportRescueAsync(active, direction: 1));
        Assert.Equal(0u, await ReportRescueAsync(active));
        Assert.True(CapsuleIn(active).IsConsumed);
        Assert.Equal(0L, await QuestRemainingAsync(active));
        var revision = RunOf(active).CurrentCellState.Revision;
        Assert.Equal(0u, await ReportRescueAsync(active));
        await DestroyCapsuleAsync(active);
        Assert.Equal(revision, RunOf(active).CurrentCellState.Revision);
        await MoveAsync(active, next);
        await MoveAsync(active, start);
        Assert.DoesNotContain(capsule, PlacedObjects(active));

        using var inactive = await EnterAsync("CapsuleOff", "capsoff", preaccepted: true);
        Assert.DoesNotContain(capsule, PlacedObjects(inactive));
        Assert.DoesNotContain(RunOf(inactive).CurrentCellState.Objects, obj => obj.Object.Code == capsule);
        await LoadAsync(inactive);
        Assert.Equal(1u, await ReportRescueAsync(inactive));

        await LeaveAsync(active);
        byte[] finish = [.. U16(0x0022), .. U16(8520), 0xFF, 0xFF, 1, 0, 0xFF, 0xFF];
        Assert.Equal(0, await RequestAsync(active, 0x0022, finish));
        Assert.Equal(0L, await QuestRemainingAsync(active));
        await ChangeAsync(new(2531, 3, "enable"));
        await OpenDungeonListAsync(active, active, ct);
        await EnterDungeonAsync(active, active, dungeon, frame => frame.Is(0, 0x001D), ct);
        Assert.DoesNotContain(capsule, PlacedObjects(active));
        await LoadAsync(active);
        await LeaveAsync(active);
        // The live client submits the completed quest from the ordinary quest panel in town.
        var town = server.Services.GetRequiredService<ITownAreaDomainService>();
        Assert.True(town.Find(new CharacterId(active.WireUserId))?.Area is { TownId: 1 });
        Assert.Equal(1, await RequestAsync(active, 0x0022, finish));
        Assert.Equal(0, await RequestAsync(active, 0x0022, finish));
        Assert.Equal(0, await RequestAsync(active, 0x001F, [.. U16(0x001F), .. U16(8520)]));
        var shards = await server.QueryAsync($"""
            SELECT coalesce(sum(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id={active.WireUserId}
            AND id=490000631
            """, ct);
        Assert.Equal(2L, Assert.Single(shards)[0]);

        using var objectReport = await EnterAsync("CapsuleObject", "capsobject", accept: true);
        await LoadAsync(objectReport);
        Assert.Equal(1L, await QuestRemainingAsync(objectReport));
        await DestroyCapsuleAsync(objectReport);
        Assert.True(CapsuleIn(objectReport).IsConsumed);
        Assert.Equal(0L, await QuestRemainingAsync(objectReport));
        Assert.Equal(0u, await ReportRescueAsync(objectReport));

        DungeonRunState RunOf(WireClient client) => runs.Find(new CharacterId(client.WireUserId))!;
        DungeonCellObjectState CapsuleIn(WireClient client) =>
            Assert.Single(RunOf(client).CurrentCellState.Objects, obj => obj.Object.Code == capsule);

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => manager.ChangeAsync(change, "placement-wire", now, ct)));

        async Task<long> QuestRemainingAsync(WireClient player) => Assert.IsType<long>(Assert.Single(await server.QueryAsync(
            $"SELECT trigger_value FROM character_active_quests WHERE character_id={player.WireUserId} AND quest_id=8520", ct))[0]);

        async Task<WireClient> EnterAsync(string name, string login, bool accept = false, bool preaccepted = false)
        {
            var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(59);
            var player = await server.EnterWorldAsync(name, login, name, ct, () => server.ExecuteSqlAsync($"""
                UPDATE characters SET tutorial_completed=1,level=59,exp={experience},last_inn_town_id=2 WHERE name='{name}';
                INSERT INTO character_invisible_flags(character_id, slot_index, flag_value)
                SELECT character_id, 1776, 1 FROM characters WHERE name='{name}';
                """, ct));
            if (preaccepted)
                await server.ExecuteSqlAsync($"INSERT INTO character_active_quests(character_id,slot,quest_id,trigger_value) VALUES({player.WireUserId},0,8520,1)", ct);
            if (accept)
            {
                var offers = player.Frames.Last(frame => frame.Is(0, 0x0015)).Body[3..].ToArray();
                Assert.Contains(Enumerable.Range(0, offers.Length / 2),
                    index => BinaryPrimitives.ReadUInt16LittleEndian(offers.AsSpan(index * 2)) == 8520);
                Assert.Equal(0, await RequestAsync(player, 0x001F, [.. U16(0x001F), .. U16(8520)]));
                await MoveToTownAreaAsync(player, 2, 2, 780, 210);
                Assert.True(server.Services.GetRequiredService<ITownAreaDomainService>().Find(new CharacterId(player.WireUserId))?.Area
                    is { TownId: 2, AreaId: 2 });
                Assert.Equal(1, await RequestAsync(player, 0x001F, [.. U16(0x001F), .. U16(8520)]));
                await MoveToTownAreaAsync(player, 2, 1, 24, 191);
                await MoveToTownAreaAsync(player, 1, 1, 205, 380);
            }
            await OpenDungeonListAsync(player, player, ct);
            await EnterDungeonAsync(player, player, dungeon, frame => frame.Is(0, 0x001D), ct);
            return player;
        }

        async Task<byte> RequestAsync(WireClient player, ushort opcode, byte[] body)
        {
            await player.SendAsync(opcode, body, ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, opcode), ct);
            await player.FenceAsync(ct);
            return reply.Body[0];
        }

        async Task<uint> ReportRescueAsync(WireClient player, byte direction = 0)
        {
            // A21 reports this quest object's destruction via SET_QUEST_TRIGGER.
            await player.SendAsync(0x0021, [.. U16(0x0021), .. U16(8520), 0x10, direction], ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, 0x0021), ct);
            Assert.True(reply.Body.Length == 7 && reply.Body[0] == 1, Convert.ToHexString(reply.Body));
            await player.FenceAsync(ct);
            return BinaryPrimitives.ReadUInt32LittleEndian(reply.Body[3..]);
        }

        async Task DestroyCapsuleAsync(WireClient player)
        {
            var death = new byte[62];
            BinaryPrimitives.WriteInt32LittleEndian(death, capsule);
            BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), player.WireUserId);
            death[29] = 1;
            await player.SendAsync(0x0027, death, ct);
            await player.FenceAsync(ct);
        }

        async Task MoveToTownAreaAsync(WireClient player, byte town, byte area, short x, short y)
        {
            var body = new byte[15];
            body[0] = town;
            body[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), x);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), y);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
        }

        async Task LeaveAsync(WireClient player)
        {
            await player.SendAsync(0x002A, [], ct);
            await player.FenceAsync(ct);
            Assert.Null(runs.Find(new CharacterId(player.WireUserId)));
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
