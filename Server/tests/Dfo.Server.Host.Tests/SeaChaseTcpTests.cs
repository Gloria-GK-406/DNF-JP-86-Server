using System.Buffers.Binary;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests;

public sealed class SeaChaseTcpTests
{
    [PvfTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Sea_chase_routes_and_clears_a_real_archive_run(bool success, bool moveBeforeReport)
    {
        await using var host = await EndToEndHostHarness.StartAsync();
        await host.VerifySeaChaseAsync(success, moveBeforeReport);
    }
}

internal sealed partial class EndToEndHostHarness
{
    public async Task VerifySeaChaseAsync(bool success, bool moveBeforeReport)
    {
        using var client = await OpenGuildRepresentativePlayerAsync("sea-chase-player", register: true);
        var stream = client.GetStream();
        await CreateGuildFixtureCharactersAsync(stream, "SeaChaser");
        await using (var db = await OpenFixtureDatabaseAsync())
        {
            await using var seed = db.CreateCommand();
            seed.CommandText = """
                -- A21 ExpTable.tbl cumulative threshold for level 68.
                UPDATE characters SET exp=261635160,level=68,highest_level=68,tutorial_completed=1,
                    town_id=9,area_id=1,pos_x=420,pos_y=150 WHERE name='SeaChaser';
                """;
            Assert.Equal(1, await seed.ExecuteNonQueryAsync(timeout.Token));
            if (success)
            {
                // The side quest has one native counter step left in this fixture.
                seed.CommandText = """
                    INSERT INTO character_active_quests(character_id,slot,quest_id,trigger_value)
                    SELECT character_id,0,12687,1 FROM characters WHERE name='SeaChaser';
                    """;
                Assert.Equal(1, await seed.ExecuteNonQueryAsync(timeout.Token));
            }
        }
        await SelectGuildFixtureCharacterAsync(stream, 0, 2);

        ushort sequence = 3;
        async Task SendAsync(ushort type, byte[] body) =>
            await stream.WriteAsync(EncodeGameClientFrame(1, type, body, sequence++), timeout.Token);

        const ushort questId = 12687;
        var trigger = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(trigger, 0x0021);
        BinaryPrimitives.WriteUInt16LittleEndian(trigger.AsSpan(2), questId);
        trigger[4] = 0x10; // First passive-object counter.
        if (success)
        {
            await SendAsync(0x0021, trigger);
            Assert.Equal(0, (await ReadUntilAsync(stream, 1, 0x0021)).Body[0]);
        }

        await SendAsync(0x000F, [0, 0]);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 0x000F)).Body);
        var select = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(select, 2006);
        select[4] = 1; // DGN2006's designated difficulty.
        await SendAsync(0x0010, select);
        GameFrame firstMap;
        do
        {
            firstMap = await ReadGameFrameAsync(stream, timeout.Token);
            Assert.False(firstMap.Command == 1 && firstMap.Type == 0x0010,
                $"DGN2006 entry refused: {Convert.ToHexString(firstMap.Body)}");
        } while (firstMap.Command != 0 || firstMap.Type != 0x001D);
        Assert.Equal(0, firstMap.Body[0]);
        Assert.Contains(BinaryPrimitives.ReadInt32LittleEndian(firstMap.Body.AsSpan(14)),
            new[] { 17073, 17140, 17141, 17142, 17143 });
        await LoadAsync();

        var report = new byte[] { success ? (byte)1 : (byte)0, 0, 0, 0 };
        if (moveBeforeReport) await SendAsync(0x002D, MoveBody(1));
        else await SendAsync(0x026D, report);
        var landing = await ReadUntilAsync(stream, 0, 0x001D);
        AssertMap(landing, success ? (byte)6 : (byte)1, success ? 17079 : 17074);
        if (moveBeforeReport) await SendAsync(0x026D, report);
        if (success)
        {
            foreach (var buff in new[] { 51, 52 })
                Assert.Equal(buff, BinaryPrimitives.ReadInt32LittleEndian((await ReadUntilAsync(stream, 0, 0x01E8)).Body.AsSpan(1)));
            Assert.Equal(Convert.FromHexString("02003300000034000000"), (await ReadUntilAsync(stream, 0, 0x01EA)).Body);
        }
        GameFrame receipt;
        do
        {
            receipt = await ReadGameFrameAsync(stream, timeout.Token);
            Assert.False(receipt.Command == 0 && receipt.Type is 0x01E8 or 0x01EA,
                $"Unexpected buff before the result receipt: {receipt.Type:X4}");
        } while (receipt.Command != 1 || receipt.Type != 0x026D);
        Assert.Equal(new byte[] { 1, 0 }, receipt.Body);

        await SendAsync(0x026D, report);
        var replay = await ReadGameFrameAsync(stream, timeout.Token);
        Assert.Equal(((byte)1, (ushort)0x026D), (replay.Command, replay.Type));
        Assert.Equal(new byte[] { 1, 0 }, replay.Body);

        for (var room = landing; ;)
        {
            await LoadAsync();
            if (success && room.Body[0] == 6)
            {
                await SendAsync(0x0021, trigger);
                var updated = (await ReadUntilAsync(stream, 1, 0x0021)).Body;
                Assert.True(updated[0] == 1, $"Quest {questId} trigger refused: {Convert.ToHexString(updated)}");
                Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(updated.AsSpan(3)));
            }
            var actorCount = room.Body[18];
            for (var index = 0; index < actorCount; index++)
            {
                var actorOffset = 19 + index * 21;
                var death = new byte[62];
                BinaryPrimitives.WriteUInt32LittleEndian(death,
                    BinaryPrimitives.ReadUInt16LittleEndian(room.Body.AsSpan(actorOffset + 6)));
                await SendAsync(0x0027, death);
            }
            var x = room.Body[0];
            if (x == 7)
            {
                AssertMap(room, 7, 17080);
                break;
            }
            await SendAsync(0x002D, MoveBody((byte)(x + 1)));
            room = await ReadUntilAsync(stream, 0, 0x001D);
            Assert.Equal(x + 1, room.Body[0]);
        }
        _ = await ReadUntilAsync(stream, 0, 0x001F);
        await SendAsync(0x002E, new byte[53]);
        _ = await ReadUntilAsync(stream, 0, 0x0023);

        await SendAsync(0x002A, []);
        if (success)
        {
            foreach (var buff in new[] { 51, 52 })
                Assert.Equal(buff, BinaryPrimitives.ReadInt32LittleEndian((await ReadUntilAsync(stream, 0, 0x01E9)).Body.AsSpan(1)));
            Assert.Equal(new byte[2], (await ReadUntilAsync(stream, 0, 0x01EA)).Body);
        }
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 0x002A)).Body);
        if (success)
        {
            var finish = new byte[10];
            BinaryPrimitives.WriteUInt16LittleEndian(finish, 0x0022);
            BinaryPrimitives.WriteUInt16LittleEndian(finish.AsSpan(2), questId);
            BinaryPrimitives.WriteUInt16LittleEndian(finish.AsSpan(4), ushort.MaxValue);
            BinaryPrimitives.WriteUInt16LittleEndian(finish.AsSpan(6), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(finish.AsSpan(8), ushort.MaxValue);
            await SendAsync(0x0022, finish);
            var completion = (await ReadUntilAsync(stream, 1, 0x0022)).Body;
            Assert.True(completion[0] == 1, $"Quest {questId} completion refused: {Convert.ToHexString(completion)}");
            await using var db = await OpenFixtureDatabaseAsync();
            await using var readback = db.CreateCommand();
            readback.CommandText = """
                SELECT COALESCE(SUM(s.count), 0) FROM item_slots s
                JOIN characters c ON s.owner_id=c.character_id
                WHERE s.owner_scope='character' AND s.kind='template' AND s.id=7772 AND c.name='SeaChaser';
                """;
            Assert.Equal(1L, await readback.ExecuteScalarAsync(timeout.Token));
        }
        return;

        async Task LoadAsync()
        {
            await SendAsync(0x0025, new byte[8]);
            _ = await ReadUntilAsync(stream, 0, 0x001E);
        }
    }

    private static byte[] MoveBody(byte x)
    {
        var body = new byte[100];
        body[0] = x;
        return body;
    }

    private static void AssertMap(GameFrame frame, byte x, int map)
    {
        Assert.Equal(x, frame.Body[0]);
        Assert.Equal(map, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.AsSpan(14)));
    }
}
