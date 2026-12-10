using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

/// <summary>Chat over a real socket: a refused line leaves the connection usable for the next one.</summary>
[Collection(CharacterizationCollection.Name)]
public sealed class ChatWireTests
{
    [PvfFact]
    public async Task Fishing_chat_pays_bait_once_and_only_settles_a_cast_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new FishingClock();
        var fit = true;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["Fishing:TownId"] = "1",
                ["Fishing:DailyAttempts"] = "3",
            },
            Decorate = services => services.Decorate<IItemDeliveryDomainService>(
                (_, inner) => new FishingInventoryCapacity(inner, () => fit)),
        }, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(17);
        using var player = await server.EnterWorldAsync("angler", "fish-wire", "Angler", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=17,exp={experience} WHERE character_id=1;", ct));
        await player.MoveToSharedAreaAsync(ct);

        async Task<string> Fish(string command, WireClient? client = null)
        {
            var actor = client ?? player;
            await actor.SendAsync(0x0011, Line(3, System.Text.Encoding.UTF8.GetBytes(command)), ct);
            var frame = await actor.ReadUntilAsync(f => f.Is(0x00, 0x01F7) && f.Body[0] == 2, ct);
            return System.Text.Encoding.UTF8.GetString(frame.Body[5..]);
        }

        async Task<long> Count(string where)
        {
            var row = Assert.Single(await server.QueryAsync(
                $"SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND {where};", ct));
            return Assert.IsType<long>(row[0]);
        }

        Assert.Contains("未开放", await Fish("!fish bait"));
        var config = new Dfo.Server.Data.Events.EventConfiguration(1, "test", true, "钓鱼", "钓鱼", "输入 !fish 查看玩法。", "", "",
            clock.Now.AddHours(-1), clock.Now.AddDays(2));
        // Operators use managed-event enable. This host has no GM page, so seed the same schedule in its private DB.
        await server.ExecuteSqlAsync($"""
            INSERT INTO event_configuration(event_id,revision,input)
            VALUES(60095,1,'{System.Text.Json.JsonSerializer.Serialize(config)}');
            """, ct);

        async Task<long> Attempts() => Assert.IsType<long>(Assert.Single(await server.QueryAsync(
            "SELECT attempts FROM event_fishing_day WHERE account_id=1 AND season_id='test';", ct))[0]);

        var framesBeforeClaim = player.Frames.Count();
        Assert.Contains("鱼饵 ×5", await Fish("!fish bait"));
        Assert.Contains(player.Frames.Skip(framesBeforeClaim), frame =>
            frame.Is(0x00, 0x000E) && frame.Body.IndexOf(BitConverter.GetBytes(490003446)) >= 0);
        Assert.Contains("已领", await Fish("!fish bait"));
        Assert.Equal(5, await Count("id=490003446"));
        Assert.Contains("抛竿", await Fish("!fish cast"));
        Assert.Contains("等待", await Fish("!fish reel"));
        Assert.Equal(5, await Count("id=490003446"));
        clock.Now = clock.Now.AddSeconds(3);
        fit = false;
        Assert.Contains("空间不足", await Fish("!fish reel"));
        Assert.Equal(5, await Count("id=490003446"));
        Assert.Equal(0, await Attempts());
        Assert.Equal(0, await Count("id IN (490003451,490003452,490003453,490003454,490003474)"));
        fit = true;
        Assert.Contains("收获", await Fish("!fish reel"));
        var settledSequence = player.LastOutboundSequence;
        Assert.Contains("没有待收", await Fish("!fish reel"));
        Assert.Equal(1, await Attempts());
        Assert.Equal(4, await Count("id=490003446"));
        Assert.Equal(1, await Count("id IN (490003451,490003452,490003453,490003454,490003474)"));
        Assert.Contains("不足", await Fish("!fish exchange"));
        Assert.Contains("抛竿", await Fish("!fish cast"));
        Assert.Contains("未消耗", await Fish("!fish cancel"));
        Assert.Contains("抛竿", await Fish("!fish cast"));
        clock.Now = clock.Now.AddSeconds(33);
        Assert.Contains("游走", await Fish("!fish reel"));
        Assert.Equal(4, await Count("id=490003446"));

        for (var i = 0; i < 2; i++)
        {
            Assert.Contains("抛竿", await Fish("!fish cast"));
            clock.Now = clock.Now.AddSeconds(3);
            await player.SendAsync(0x0011, Line(3, "!fish reel"u8), ct, replaySequence: settledSequence);
            await player.FenceAsync(ct);
            Assert.Equal(4 - i, await Count("id=490003446"));
            Assert.Contains("收获", await Fish("!fish reel"));
        }
        Assert.Contains("次数已用完", await Fish("!fish cast"));
        Assert.Contains("2 档鱼饵 ×1", await Fish("!fish exchange 2"));
        Assert.Contains("不足", await Fish("!fish exchange 2"));
        Assert.Equal(0, await Count("id IN (490003451,490003452,490003453,490003454,490003474)"));
        Assert.Equal(1, await Count("id=490003447"));
        Assert.Contains("已领", await Fish("!fish bait"));

        clock.Now = clock.Now.AddDays(1);
        Assert.Contains("鱼饵 ×5", await Fish("!fish bait"));
        Assert.Contains("抛竿", await Fish("!fish cast 2"));
        var (mid, ticket) = await server.IssueTicketAsync("fish-wire", ct);
        using var again = await server.ConnectAsync("angler-again", ct);
        await again.LoginAsync(mid, ticket, ct);
        await again.SelectCharacterAsync(ct);
        Assert.Contains(again.Frames, frame => frame.Is(0x00, 0x006C) && frame.Body.IndexOf("!fish"u8) >= 0);
        await again.MoveToSharedAreaAsync(ct);
        clock.Now = clock.Now.AddSeconds(3);
        Assert.Contains("没有待收", await Fish("!fish reel", again));
        Assert.Contains("已领", await Fish("!fish bait", again));
        Assert.Equal(1, await Count("id=490003447"));
        Assert.Contains("抛竿", await Fish("!fish cast 2", again));
        clock.Now = clock.Now.AddSeconds(3);
        Assert.Contains("收获", await Fish("!fish reel", again));
        Assert.Equal(0, await Count("id=490003447"));
    }

    private sealed class FishingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FishingInventoryCapacity(IItemDeliveryDomainService inner, Func<bool> fits) : IItemDeliveryDomainService
    {
        public ValueTask<long> PendingQuantityAsync(CharacterId character, int itemId, CancellationToken ct) =>
            inner.PendingQuantityAsync(character, itemId, ct);

        public ValueTask<ItemDeliveryReceipt> GrantToInventoryAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> items, string source, CancellationToken ct,
            bool mailOverflow, ItemDeliveryOptions? options = null)
        {
            if (source == "钓鱼")
            {
                Assert.False(mailOverflow);
                Assert.Equal(ItemDeliveryOptions.FullInventory, options);
                if (!fits()) throw new ContainerAdditionException(ContainerAdditionFailure.NoRoom);
            }
            return inner.GrantToInventoryAsync(account, character, items, source, ct, mailOverflow, options);
        }

        public ValueTask<ItemDeliveryReceipt> GrantByMailAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> items, string subject, CancellationToken ct, ItemDeliveryOptions? options = null) =>
            inner.GrantByMailAsync(account, character, items, subject, ct, options);
    }

    [PvfFact]
    public async Task A_refused_mode_is_answered_and_the_next_area_line_comes_back_to_the_speaker()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        using var speaker = await server.EnterWorldAsync("speaker", "chat-speaker", "ChatSpeaker", timeout.Token);
        await speaker.MoveToSharedAreaAsync(timeout.Token);

        await speaker.SendAsync(0x0011, Line(0, "server only"u8), timeout.Token);
        var refusal = await speaker.ReadUntilAsync(frame => frame.Is(0x01, 0x0011), timeout.Token);
        Assert.Equal(new byte[] { 0x00, 0x11 }, refusal.Body.ToArray());

        await speaker.SendAsync(0x0011, Line(3, "hello"u8), timeout.Token);
        var line = await speaker.ReadUntilAsync(frame => frame.Is(0x00, 0x000C), timeout.Token);
        Assert.Equal([0x03, .. BitConverter.GetBytes(speaker.WireUserId), 0x00, 5, 0, 0, 0, .. "hello"u8],
            line.Body.ToArray());

        await speaker.FenceAsync(timeout.Token);
        Assert.False(speaker.IsClosed);
        Assert.DoesNotContain(speaker.Frames, frame => frame.Is(0x01, 0x0011) && frame.Body[0] != 0);
    }

    [PvfFact]
    public async Task A_link_carries_current_equipment_and_the_archive_name_to_another_client()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        const int itemId = 100070166;
        const int seed = 999999998;
        // Insert the captured template as a world item in this fixture's private character bag.
        var core = new byte[82];
        core[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), itemId);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), seed);
        core[9] = 8;
        BinaryPrimitives.WriteUInt16LittleEndian(core.AsSpan(10), 22);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(21), -1);
        core[66] = 0xFF;
        using var a = await server.EnterWorldAsync("a", "link-a", "LinkSpeaker", timeout.Token, () =>
            server.ExecuteSqlAsync($"""
                INSERT INTO items(item_core) VALUES(X'{Convert.ToHexString(core)}');
                INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                SELECT 'character',character_id,0,20,'world',last_insert_rowid(),last_insert_rowid(),1
                FROM characters WHERE CAST(name AS TEXT)='LinkSpeaker';
                """, timeout.Token));
        using var b = await server.EnterWorldAsync("b", "link-b", "LinkReader", timeout.Token);
        await a.MoveToSharedAreaAsync(timeout.Token);
        await b.MoveToSharedAreaAsync(timeout.Token);

        var record = new byte[140];
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(4), itemId);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(8), seed);
        record[12] = 31;
        await a.SendAsync(0x01A9, [.. Line(3, "\u007f\u007f[client label]\u007f"u8), 1, .. record], timeout.Token);

        var delivered = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x0173), timeout.Token);
        var body = delivered.Body.ToArray();
        Assert.Equal([3, .. BitConverter.GetBytes(a.WireUserId), 0, .. Counted("\u007f\u007f[永恒烈焰铠甲]\u007f"u8)], body[..^141]);
        Assert.Equal(1, body[^141]);
        Assert.Equal(itemId, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(body.Length - 136)));
        Assert.Equal((byte)8, body[^128]);
        Assert.Equal((ushort)22, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(body.Length - 126)));
    }

    [PvfFact]
    public async Task A_conversation_opens_on_both_sides_carries_a_line_to_the_other_and_tells_who_left()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        using var a = await server.EnterWorldAsync("a", "conversation-a", "TalkerA", timeout.Token);
        using var b = await server.EnterWorldAsync("b", "conversation-b", "TalkerB", timeout.Token);

        await a.SendAsync(0x01A3, Counted("TalkerB"u8), timeout.Token);
        var opened = await a.ReadUntilAsync(frame => frame.Is(0x00, 0x016A), timeout.Token);
        var told = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x016A), timeout.Token);
        var id = opened.Body.Slice(1, 4).ToArray();
        Assert.Equal([0x00, .. id, 0x02, .. Counted("TalkerB"u8), .. Counted("TalkerA"u8)], opened.Body.ToArray());
        Assert.Equal([0x00, .. id, 0x02, .. Counted("TalkerA"u8), .. Counted("TalkerB"u8)], told.Body.ToArray());

        await a.SendAsync(0x0011, [.. Line(43, "hi"u8, BinaryPrimitives.ReadUInt32LittleEndian(id)), .. Counted("TalkerA"u8), 0], timeout.Token);
        var line = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x016F), timeout.Token);
        Assert.Equal([.. id, .. Counted("TalkerA"u8), .. Counted("hi"u8)], line.Body.ToArray());

        await a.SendAsync(0x01A5, id, timeout.Token);
        var left = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x016E), timeout.Token);
        Assert.Equal([.. id, .. Counted("TalkerA"u8)], left.Body.ToArray());

        await a.FenceAsync(timeout.Token);
        Assert.False(a.IsClosed);
        Assert.DoesNotContain(a.Frames, frame => frame.Is(0x00, 0x016F) || frame.Is(0x01, 0x0011));
    }

    [PvfFact]
    public async Task Returning_to_selection_tells_the_other_member_of_the_conversation()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        using var a = await server.EnterWorldAsync("a", "conversation-return-a", "ReturnA", timeout.Token);
        using var b = await server.EnterWorldAsync("b", "conversation-return-b", "ReturnB", timeout.Token);
        var id = await OpenAsync(a, b, "ReturnB"u8.ToArray(), timeout.Token);

        await a.SendAsync(0x0007, [], timeout.Token);

        var left = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x016E), timeout.Token);
        Assert.Equal([.. id, .. Counted("ReturnA"u8)], left.Body.ToArray());
    }

    [PvfFact]
    public async Task Logging_in_again_on_another_connection_tells_the_other_member_of_the_conversation()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        await using var server = await CharacterizationHost.StartAsync(null, timeout.Token);
        using var a = await server.EnterWorldAsync("a", "conversation-again-a", "AgainA", timeout.Token);
        using var b = await server.EnterWorldAsync("b", "conversation-again-b", "AgainB", timeout.Token);
        var id = await OpenAsync(a, b, "AgainB"u8.ToArray(), timeout.Token);

        var (mId, ticket) = await server.IssueTicketAsync("conversation-again-a", timeout.Token);
        using var again = await server.ConnectAsync("a-again", timeout.Token);
        await again.LoginAsync(mId, ticket, timeout.Token);
        await again.SelectCharacterAsync(timeout.Token);

        var left = await b.ReadUntilAsync(frame => frame.Is(0x00, 0x016E), timeout.Token);
        Assert.Equal([.. id, .. Counted("AgainA"u8)], left.Body.ToArray());
    }

    private static async Task<byte[]> OpenAsync(WireClient from, WireClient to, byte[] toName, CancellationToken cancellationToken)
    {
        await from.SendAsync(0x01A3, Counted(toName), cancellationToken);
        var opened = await from.ReadUntilAsync(frame => frame.Is(0x00, 0x016A), cancellationToken);
        _ = await to.ReadUntilAsync(frame => frame.Is(0x00, 0x016A), cancellationToken);
        return opened.Body.Slice(1, 4).ToArray();
    }

    private static byte[] Counted(ReadOnlySpan<byte> bytes) => [.. BitConverter.GetBytes(bytes.Length), .. bytes];

    private static byte[] Line(byte mode, ReadOnlySpan<byte> text, uint aux = 0)
    {
        var body = new byte[1 + 2 + 4 + 4 + text.Length];
        body[0] = mode;
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(3), aux);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), text.Length);
        text.CopyTo(body.AsSpan(11));
        return body;
    }
}
