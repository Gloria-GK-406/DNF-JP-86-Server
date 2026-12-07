using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class GrowthSupportNpcWireTests
{
    [PvfFact]
    public async Task Native_shop_and_wish_use_real_shards_and_both_experience_outcomes()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Settings = new Dictionary<string, string?> { ["GrowthSupport:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var delivery = server.Services.GetRequiredService<IItemDeliveryDomainService>();
        var scale = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale();
        const int eventId = 2531;
        const int shards = 490000631;
        const int box = 490000630;
        const int shopCapsule = 490000627;
        var now = CharacterizationHost.Now;
        await ChangeAsync(new(eventId, 0, "configure", "Growth Support", "Growth", "", "", "", now.AddDays(-1), now.AddDays(1)));
        await ChangeAsync(new(eventId, 1, "enable"));

        using var low = await EnterAsync("capsulelow", "WishLow", 1, scale.ExperienceForLevel(58), hardcore: false);
        var materialSlot = await ClaimAsync(low, 1, shards);
        Assert.Equal(0, (await WishAsync(low, materialSlot)).Body[0]); // Outside the plaza.
        await MoveToPlazaAsync(low);
        Assert.Equal(0, (await WishAsync(low, -1)).Body[0]);
        Assert.Equal(0, (await WishAsync(low, materialSlot + 1)).Body[0]); // Wrong pile must not debit a different slot.
        Assert.Equal(6L, await CountItemAsync(1, shards));
        var purchase = await RequestAsync(low, 0x0015, Ints(shopCapsule, 1, 1241, 20076));
        Assert.True(purchase.Body[0] == 1, $"Capsule shop reply: {Convert.ToHexString(purchase.Body)}");
        Assert.Equal(3L, await CountItemAsync(1, shards));
        Assert.Equal(1L, await CountItemAsync(1, shopCapsule));

        AssertWishResult(await WishAsync(low, materialSlot), box);
        Assert.Equal(1L, await CountItemAsync(1, shards));
        Assert.Equal(0, (await WishAsync(low, materialSlot)).Body[0]);
        Assert.Equal(1L, await NumberAsync($"SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id={box}"));
        var boxSlot = await ClaimAsync(low, 1, box);
        Assert.Equal(1L, await CountItemAsync(1, box));
        var openBox = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(openBox, checked((short)boxSlot));
        await RequestAsync(low, 0x00A0, openBox);
        Assert.Equal(0L, await CountItemAsync(1, box));
        Assert.Equal(2L, await NumberAsync($"""
            SELECT SUM(count) FROM item_slots WHERE owner_scope='character' AND owner_id=1
                AND id BETWEEN 490000626 AND 490000645 AND id NOT IN ({box},{shards})
            """));

        var floor = scale.ExperienceForLevel(58);
        var next = scale.ExperienceForLevel(59);
        using var high = await EnterAsync("capsulehigh", "WishHigh", 2, (next - floor) * 90 / 100 + floor, hardcore: false);
        var highSlot = await ClaimAsync(high, 2, shards);
        await MoveToPlazaAsync(high);
        AssertWishResult(await WishAsync(high, highSlot), -1);
        Assert.Contains(high.Frames, frame => frame.Is(0, 0x0025));
        Assert.Equal(59L, await NumberAsync("SELECT level FROM characters WHERE character_id=2"));
        Assert.Equal(4L, await CountItemAsync(2, shards));
        Assert.Equal(1L, await NumberAsync($"SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id={box}"));

        using var hardcore = await EnterAsync("capsulehc", "WishHardcore", 3, floor, hardcore: true);
        var hardcoreSlot = await ClaimAsync(hardcore, 3, shards);
        await MoveToPlazaAsync(hardcore);
        Assert.Equal(0, (await WishAsync(hardcore, hardcoreSlot)).Body[0]);
        Assert.Equal(0, (await RequestAsync(hardcore, 0x0015, Ints(shopCapsule, 1, 1241, 20076))).Body[0]);
        Assert.Equal(6L, await CountItemAsync(3, shards));

        await ChangeAsync(new(eventId, 2, "disable"));
        Assert.Equal(0, (await WishAsync(high, highSlot)).Body[0]);
        Assert.Equal(0, (await RequestAsync(high, 0x0015, Ints(shopCapsule, 1, 1241, 20076))).Body[0]);
        Assert.Equal(4L, await CountItemAsync(2, shards));

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => manager.ChangeAsync(change, "wish-wire-test", now, ct)));

        Task<WireClient> EnterAsync(string login, string name, int id, uint exp, bool hardcore) =>
            server.EnterWorldAsync(name, login, name, ct, async () =>
            {
                // Reach specific experience thresholds without repeating unrelated dungeon progression.
                await server.ExecuteSqlAsync($"""
                    UPDATE characters SET level=58,exp={exp},tutorial_completed=1,last_inn_town_id=2 WHERE character_id={id};
                    UPDATE character_condition SET is_hardcore_mode={(hardcore ? 1 : 0)} WHERE character_id={id};
                    """, ct);
                await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
                    () => delivery.GrantByMailAsync(new(id), new(id), [new(shards, 6)], "Wish test shards", ct)));
            });

        async Task<int> ClaimAsync(WireClient player, int character, int item)
        {
            Assert.Equal(1, (await RequestAsync(player, 0x0060, [])).Body[0]);
            var attachment = await NumberAsync($"""
                SELECT a.attachment_id FROM mailbox_attachments a JOIN mailbox_messages m ON m.message_id=a.message_id
                WHERE m.receiver_character_id={character} AND a.item_template_id={item} AND a.claimed_flag=0
                """);
            Assert.Equal(1, (await RequestAsync(player, 0x005F, Ints(checked((int)attachment + 0x40000000)))).Body[0]);
            return checked((int)await NumberAsync($"SELECT slot_index FROM item_slots WHERE owner_scope='character' AND owner_id={character} AND id={item}"));
        }

        Task<long> CountItemAsync(int character, int item) => NumberAsync($"""
            SELECT coalesce(sum(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id={character} AND id={item}
            """);
        async Task<long> NumberAsync(string query) => Assert.IsType<long>(Assert.Single(await server.QueryAsync(query, ct))[0]);

        async Task MoveToPlazaAsync(WireClient player)
        {
            var body = new byte[15];
            body[0] = 2;
            body[1] = 2;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 780);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 210);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
        }

        Task<WireFrame> WishAsync(WireClient player, int slot)
        {
            var body = new byte[18];
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), slot);
            return RequestAsync(player, 0x0474, body);
        }

        async Task<WireFrame> RequestAsync(WireClient player, ushort opcode, byte[] body)
        {
            await player.SendAsync(opcode, body, ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, opcode), ct);
            await player.FenceAsync(ct);
            return reply;
        }
    }

    private static void AssertWishResult(WireFrame reply, int result)
    {
        Assert.Equal(9, reply.Body.Length);
        Assert.Equal(1, reply.Body[0]);
        Assert.Equal(result, BinaryPrimitives.ReadInt32LittleEndian(reply.Body[5..]));
    }

    private static byte[] Ints(params int[] values)
    {
        var bytes = new byte[values.Length * sizeof(int)];
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), values[index]);
        return bytes;
    }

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
