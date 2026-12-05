using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests;

public sealed class CardGameTcpTests
{
    [PvfFact]
    public async Task Packaged_host_exposes_card_game_and_settles_play_compound_and_claim()
    {
        await using var host = await EndToEndHostHarness.StartAsync();
        await host.VerifyCardGameAsync();
    }
}

internal sealed partial class EndToEndHostHarness
{
    public async Task VerifyCardGameAsync()
    {
        const string loginId = "card-game-player";
        const string password = "card game fixture password";
        using var registration = await http.PostAsJsonAsync(GateProbe.Register, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await http.PostAsJsonAsync(GateProbe.Login, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginDoc = JsonDocument.Parse(await login.Content.ReadAsStreamAsync(timeout.Token));
        using var client = await LoginGameAsync(new(GameHost, AdvertisedGamePort),
            loginDoc.RootElement.GetProperty("mId").GetString()!, loginDoc.RootElement.GetProperty("ticket").GetString()!);
        var stream = client.GetStream();
        await Send(5, [0, .. EncodeDStrings("CardTester"), 0], 1);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);

        int[] deck = [490000280, 490000281, 490000282, 490000283, 490000284];
        int[] materials = [490000247, 490000258];
        await using var database = await OpenFixtureDatabaseAsync();
        await using (var seed = database.CreateCommand())
        {
            seed.CommandText = """
                UPDATE characters SET level=86,exp=1046561640,town_id=2,area_id=0,last_inn_town_id=2,pos_x=450,pos_y=180 WHERE name='CardTester';
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2285,1,@settings),(2311,1,@settings),(2312,1,@settings);
                """;
            var now = DateTimeOffset.UtcNow;
            var settings = new EventConfiguration(1, "initial", true, "卡牌活动", "卡牌", "", "", "",
                now.AddHours(-1), now.AddHours(1));
            seed.Parameters.AddWithValue("@settings", JsonSerializer.Serialize(settings));
            Assert.Equal(4, await seed.ExecuteNonQueryAsync(timeout.Token));

            seed.Parameters.Clear();
            seed.CommandText = """
                INSERT INTO items(item_core) VALUES(@core);
                INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                SELECT 'character',character_id,0,@slot,'template',@id,last_insert_rowid(),1 FROM characters WHERE name='CardTester';
                """;
            var slot = seed.Parameters.AddWithValue("@slot", 233);
            var item = seed.Parameters.AddWithValue("@id", 0);
            var core = new byte[82];
            core[0] = 10; // Activity cards are profession materials.
            Put(core, 5, 1);
            seed.Parameters.AddWithValue("@core", core);
            foreach (var (card, index) in deck.Concat(materials).Select((card, index) => (card, index)))
            {
                slot.Value = 233 + index;
                item.Value = card;
                Put(core, 1, card);
                Assert.Equal(2, await seed.ExecuteNonQueryAsync(timeout.Token));
            }
        }

        await Send(4, [0, 0], 2);
        Assert.Equal((byte)2, (await ReadUntilAsync(stream, 0, 0x027F)).Body[0]);
        var npc = (await ReadUntilAsync(stream, 0, 0x027F)).Body;
        Assert.Equal((byte)1, npc[0]);
        Assert.Equal(npc.Length - 5, Get(npc, 1));
        Assert.Contains("[npc]20137", Encoding.ASCII.GetString(npc, 5, npc.Length - 5));
        Assert.All(await Progress(), b => Assert.Equal((byte)0, b));

        await Send(0x04BC, Move(1, cards: [.. deck.Take(4), 490000285]), 3);
        Assert.Equal(new byte[] { 0, 0x11 }, await Response(0x04BC));
        var begin = Move(1, cards: deck);
        await Send(0x04BC, begin, 4);
        var start = await Response(0x04BC);
        Assert.Equal(69, start.Length);
        Assert.Equal(1, Get(start, 5));
        Assert.Equal(deck, Enumerable.Range(0, 5).Select(i => Get(start, 9 + i * 4)));
        Assert.Equal((byte)1, (await Progress())[0]);

        await Send(0x04BC, begin, 4);
        for (var i = 0; i < 3; i++)
        {
            await Send(0x04BC, Move(2, card: deck[i]), checked((ushort)(5 + i)));
            var turn = await Response(0x04BC);
            Assert.Equal(2, Get(turn, 5));
            Assert.Equal(1, Get(turn, 49));
            Assert.Equal(i == 2 ? 1 : 0, Get(turn, 53));
            var progress = await Progress();
            Assert.Equal((byte)1, progress[0]);
            Assert.Equal(i == 2 ? 1 : 0, Get(progress, 15));
            Assert.Equal(i == 2 ? 1 : 0, Get(progress, 47));
        }

        await Send(0x0024, [2, 69, 0x90, 0x01, 0xEA, 0x00], 8);
        var camp = (await ReadUntilAsync(stream, 0, 0x0018)).Body;
        Assert.Equal(new byte[] { 2, 69 }, camp[..2]);

        var illegal = new byte[22];
        Put(illegal, 14, 238);
        Put(illegal, 18, 238);
        await Send(0x04BD, illegal, 9);
        Assert.Equal(new byte[] { 0, 0x13 }, await Response(0x04BD));

        var synthesis = new byte[22];
        Put(synthesis, 14, 238);
        Put(synthesis, 18, 239);
        await Send(0x04BD, synthesis, 10);
        var compound = await Response(0x04BD);
        Assert.Equal(18, compound.Length);
        Assert.Equal(materials[0], Get(compound, 10));
        Assert.Equal(materials[1], Get(compound, 14));
        Assert.InRange(Get(compound, 6), 490000247, 490000268);
        Assert.Equal(1, Get(await Progress(), 43));

        await Send(0x04BD, synthesis, 10);
        await Send(0x04BC, Move(4, reward: 0), 11);
        Assert.Equal(4, Get(await Response(0x04BC), 5));
        var claimed = await Progress();
        Assert.Equal((byte)2, claimed[5]);
        Assert.Equal(1, Get(claimed, 43));

        await Send(0x04BC, Move(4, reward: 0), 12);
        Assert.Equal(new byte[] { 0, 0x11 }, await Response(0x04BC));

        await using var read = database.CreateCommand();
        read.CommandText = "SELECT SUM(count) FROM item_slots WHERE owner_scope='character' AND id BETWEEN 490000247 AND 490000290;";
        Assert.Equal(6L, await read.ExecuteScalarAsync(timeout.Token));
        read.CommandText = "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=490000604;";
        Assert.Equal(1L, await read.ExecuteScalarAsync(timeout.Token));
        read.CommandText = "SELECT progress FROM event_card_game WHERE season_id='initial';";
        var stored = JsonSerializer.Deserialize<CardGameProgress>(Assert.IsType<string>(await read.ExecuteScalarAsync(timeout.Token)));
        Assert.NotNull(stored);
        Assert.Equal(1, stored.WinsByDifficulty[0]);
        Assert.Equal(1, stored.Compounds);
        Assert.Equal(1, stored.Claimed);

        await Send(3, [0], 13);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 3)).Body);
        client.Dispose();
        using var nextLogin = await http.PostAsJsonAsync(GateProbe.Login, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, nextLogin.StatusCode);
        using var nextLoginDoc = JsonDocument.Parse(await nextLogin.Content.ReadAsStreamAsync(timeout.Token));
        using var reconnected = await LoginGameAsync(new(GameHost, AdvertisedGamePort),
            nextLoginDoc.RootElement.GetProperty("mId").GetString()!, nextLoginDoc.RootElement.GetProperty("ticket").GetString()!);
        stream = reconnected.GetStream();
        await Send(4, [0, 0], 1);
        var restored = await Progress();
        Assert.Equal((byte)2, restored[5]);
        Assert.Equal(1, Get(restored, 43));
        Assert.Equal(1, Get(restored, 47));

        ushort sequence = 2;
        for (var attempt = 2; attempt <= 5; attempt++)
        {
            await Send(0x04BC, begin, sequence++);
            Assert.Equal(1, Get(await Response(0x04BC), 5));
            Assert.Equal((byte)attempt, (await Progress())[0]);
            await Send(0x04BC, Move(3), sequence++);
            Assert.Equal(3, Get(await Response(0x04BC), 5));
            Assert.Equal(1, Get(await Progress(), 47));
        }
        await Send(0x04BC, begin, sequence++);
        Assert.Equal(new byte[] { 0, 0x11 }, await Response(0x04BC));
        await Send(0x0024, [2, 1, 0xDA, 0x01, 0xE9, 0x00], sequence++);
        _ = await ReadUntilAsync(stream, 0, 0x0018);
        await Send(0x0024, [2, 0, 0xDA, 0x01, 0xE9, 0x00], sequence);
        Assert.Equal((byte)2, (await ReadUntilAsync(stream, 0, 0x027F)).Body[0]);
        Assert.Equal((byte)1, (await ReadUntilAsync(stream, 0, 0x027F)).Body[0]);
        Assert.Equal((byte)5, (await Progress())[0]);

        async Task Send(ushort type, byte[] body, ushort sequence) =>
            await stream.WriteAsync(EncodeGameClientFrame(1, type, body, sequence), timeout.Token);
        async Task<byte[]> Response(ushort type) => (await ReadUntilAsync(stream, 1, type)).Body;
        async Task<byte[]> Progress()
        {
            var body = (await ReadUntilAsync(stream, 0, 0x0499)).Body;
            Assert.Equal(51, body.Length);
            return body;
        }

        static byte[] Move(int action, int[]? cards = null, int card = 0, int reward = 0)
        {
            var body = new byte[50];
            Put(body, 14, action);
            if (cards is not null)
                for (var i = 0; i < cards.Length; i++) Put(body, 22 + 4 * i, cards[i]);
            Put(body, 42, card);
            Put(body, 46, reward);
            return body;
        }

        static int Get(byte[] body, int offset) => BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(offset));
        static void Put(byte[] body, int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset), value);
    }
}
