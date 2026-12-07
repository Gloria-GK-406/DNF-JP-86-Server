using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class LuckyBalloonNpcWireTests
{
    [PvfTheory]
    [InlineData(2, 0)]
    [InlineData(14, 3)]
    [InlineData(22, 0)]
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
            EndsAt: CharacterizationHost.Now.AddDays(1), Parameters: JsonSerializer.SerializeToElement(new { dailyBoxLimit = 3 })));
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("lucky-balloon", "balloon-wire", "BalloonTest", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={experience}, tutorial_completed=1, last_inn_town_id={townId}", ct));
        await player.FenceAsync(ct);
        Assert.Equal(new byte[] { 2 }, Operations(player.Frames));
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x049D));
        var purchase = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(0), 490002133);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(8), 1286);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(12), 20176);
        await BuyAsync(0);

        await RefreshAsync("enable", [2, 1]);
        var identity = Assert.Single(await server.QueryAsync("SELECT character_id,account_id FROM characters;", ct));
        var delivery = server.Services.GetRequiredService<IItemDeliveryDomainService>();
        var delivered = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            await delivery.GrantToInventoryAsync(new(Convert.ToInt32(identity[1])), new(Convert.ToInt32(identity[0])),
                [new(490002056, 1), new(490002057, 4)], "balloon-wire", ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory)));
        var box = Assert.Single(delivered.Inventory, item => item.Snapshot.ItemId == 490002057);
        Assert.False(box.Snapshot.Lifetime.IsPermanent);
        var slot = A21InventoryLayout.ToGameSlot(box.Slot);
        var rightClick = new byte[19];
        BinaryPrimitives.WriteUInt32LittleEndian(rightClick.AsSpan(7), 149);
        var coin = Assert.Single(delivered.Inventory, item => item.Snapshot.ItemId == 490002056);
        BinaryPrimitives.WriteInt16LittleEndian(rightClick, checked((short)A21InventoryLayout.ToGameSlot(coin.Slot).Index));
        await player.SendAsync(0x0204, rightClick, ct);
        Assert.Equal((byte)0, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0204), ct)).Body[0]);
        await player.FenceAsync(ct);

        BinaryPrimitives.WriteInt16LittleEndian(rightClick, checked((short)slot.Index));
        var beforeOpen = player.Frames.Count();
        await player.SendAsync(0x0204, rightClick, ct);
        var openSequence = player.LastOutboundSequence;
        var reply = await player.ReadUntilAsync(frame => frame.Is(1, 0x0204), ct);
        Assert.Equal((byte)1, reply.Body[0]);
        Assert.Equal((uint)149, BinaryPrimitives.ReadUInt32LittleEndian(reply.Body[4..]));
        await AssertBoxFeedbackAsync(beforeOpen, 1);

        var beforeReplay = player.Frames.Count();
        await player.SendAsync(0x0204, rightClick, ct, replaySequence: openSequence);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeReplay), frame => frame.Is(0, 0x049D));

        var use = new byte[11];
        BinaryPrimitives.WriteInt16LittleEndian(use, checked((short)slot.Index));
        use[2] = (byte)slot.Space;
        BinaryPrimitives.WriteInt32LittleEndian(use.AsSpan(7), 490002057);
        beforeOpen = player.Frames.Count();
        await player.SendAsync(0x002C, use, ct);
        Assert.Equal((byte)1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x002C), ct)).Body[0]);
        await AssertBoxFeedbackAsync(beforeOpen, 2);
        var chatText = "!balloon box"u8.ToArray();
        var chat = new byte[11 + chatText.Length];
        chat[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(chat.AsSpan(7), chatText.Length);
        chatText.CopyTo(chat, 11);
        beforeOpen = player.Frames.Count();
        await player.SendAsync(0x0011, chat, ct);
        await AssertBoxFeedbackAsync(beforeOpen, 3);
        await player.SendAsync(0x0204, rightClick, ct);
        Assert.Equal((byte)0, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0204), ct)).Body[0]);
        var inventory = await CarriedDartsAsync();
        Assert.Equal(3, inventory.Sum());
        var color = Array.FindIndex(inventory, count => count > 0);
        var throwDart = new byte[22];
        BinaryPrimitives.WriteInt32LittleEndian(throwDart.AsSpan(18), color);
        var beforeThrow = player.Frames.Count();
        await player.SendAsync(0x04D9, throwDart, ct);
        Assert.Equal((byte)1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x04D9), ct)).Body[0]);
        await player.FenceAsync(ct);
        Assert.Contains(player.Frames.Skip(beforeThrow), frame => frame.Is(0, 0x000E));
        inventory[color]--;
        Assert.Equal(inventory, await CarriedDartsAsync());
        await BuyAsync(1);
        await BuyAsync(0);
        await RefreshAsync("disable", [2]);
        await RefreshAsync("enable", [2, 1]);

        async Task AssertBoxFeedbackAsync(int before, int balance)
        {
            await player.FenceAsync(ct);
            var frames = player.Frames.Skip(before).ToArray();
            Assert.DoesNotContain(frames, frame => frame.Is(0, 0x04B0));
            Assert.DoesNotContain(frames, frame => frame.Is(0, 0x01F7));
            var board = Assert.Single(frames, frame => frame.Is(0, 0x049D));
            var carried = await CarriedDartsAsync();
            Assert.Equal(balance, carried.Sum());
            Assert.Equal(carried, Enumerable.Range(0, 4)
                .Select(color => BinaryPrimitives.ReadInt32LittleEndian(board.Body[(5 + 4 * color)..])));
            var awardedDart = frames.Where(frame => frame.Is(0, 0x000E)).Any(frame => Enumerable.Range(0, 4)
                .Any(color => frame.Body.IndexOf(BitConverter.GetBytes(490002058 + color)) >= 0));
            Assert.True(awardedDart, "Expected a real dart in the standard inventory update.");
        }

        async Task<int[]> CarriedDartsAsync()
        {
            var counts = new int[4];
            for (var color = 0; color < counts.Length; color++)
            {
                var itemCode = Convert.ToHexString(BitConverter.GetBytes(490002058 + color));
                var rows = await server.QueryAsync($"""
                    SELECT coalesce(sum(s.count), 0)
                    FROM item_slots s JOIN items i ON i.item_uid = s.core_uid
                    WHERE s.owner_scope = 'character' AND s.owner_id = {player.WireUserId}
                      AND substr(i.item_core, 2, 4) = X'{itemCode}'
                    """, ct);
                counts[color] = Convert.ToInt32(Assert.Single(rows)[0]);
            }
            return counts;
        }

        async Task BuyAsync(byte expected)
        {
            await player.SendAsync(0x0015, purchase, ct);
            Assert.Equal(expected, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0015), ct)).Body[0]);
            await player.FenceAsync(ct);
        }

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
            Assert.Equal(expected, refresh.Where(frame => frame.Is(0, 0x027F) && frame.Body.Length >= 5
                && Encoding.ASCII.GetString(frame.Body[5..]) == $"[map]{townId} {areaId}[/map][npc]20176 `right` 365 290 0[/npc]")
                .Select(frame => frame.Body[0]));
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
