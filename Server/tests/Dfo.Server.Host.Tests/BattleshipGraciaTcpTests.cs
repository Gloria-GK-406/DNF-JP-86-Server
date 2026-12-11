using Dfo.Server.Application.Events;
using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests;

public sealed class BattleshipGraciaTcpTests
{
    [PvfFact]
    public async Task Native_selection_path_enforces_progress_and_spawns_the_deck_walkers()
    {
        await using var host = await EndToEndHostHarness.StartAsync();
        await host.VerifyBattleshipGraciaAsync();
    }
}

internal sealed partial class EndToEndHostHarness
{
    public async Task VerifyBattleshipGraciaAsync()
    {
        using var client = await OpenGuildRepresentativePlayerAsync("carrier-fixture", register: true);
        var stream = client.GetStream();
        await CreateGuildFixtureCharactersAsync(stream, "CarrierFixture");

        await using (var database = await OpenFixtureDatabaseAsync())
        await using (var seed = database.CreateCommand())
        {
            seed.CommandText = """
                UPDATE characters SET level=60,exp=@exp,tutorial_completed=1 WHERE name='CarrierFixture';
                INSERT INTO event_configuration(event_id,revision,input) VALUES(109,1,@input);
                """;
            var services = new ServiceCollection().AddLogging();
            new InfrastructureModule().ConfigureServices(services, new ConfigurationBuilder().Build());
            using var content = services.BuildServiceProvider();
            var scale = new CharacterExperienceScale(content.GetRequiredService<IDungeonExperienceProgressionPolicySource>().Load().LevelThresholds);
            seed.Parameters.AddWithValue("@exp", scale.ExperienceForLevel(60));
            seed.Parameters.AddWithValue("@input", JsonSerializer.Serialize(
                BattleshipGraciaEvent.Definition.InitialConfiguration with { Enabled = true }));
            Assert.Equal(2, await seed.ExecuteNonQueryAsync(timeout.Token));
        }

        ushort sequence = 2;
        await stream.WriteAsync(EncodeGameClientFrame(1, 4, [0, 0], sequence++), timeout.Token);
        Assert.Equal((byte)1, (await ReadUntilAsync(stream, 1, 4)).Body[0]);
        var info = await ReadUntilAsync(stream, 0, 0x006C, maximumFrames: 512);
        Assert.Contains(109, ReadEventIds(info.Body));

        // The client asks for area 2:70 when it uses the NPC route. This fixture drives the
        // server packets and leaves the native menu and map rendering to client acceptance.
        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0024, [2, 70, 0xD7, 0, 0xF8, 0], sequence++), timeout.Token);
        await SelectGate();
        await Select(4109);
        Assert.Equal(new byte[] { 0, 0x13 }, (await ReadUntilAsync(stream, 1, 0x0010)).Body.Take(2));

        await Select(4108);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 0x000F)).Body);
        Assert.Equal(4108, BinaryPrimitives.ReadInt32LittleEndian((await ReadUntilAsync(stream, 0, 0x001C)).Body));
        Assert.Equal(25522, BinaryPrimitives.ReadInt32LittleEndian((await ReadUntilAsync(stream, 0, 0x001D)).Body.AsSpan(14)));

        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0025, new byte[8], sequence++), timeout.Token);
        Assert.Equal(new byte[5], (await ReadUntilAsync(stream, 0, 0x001E)).Body);
        var remaining = await ReadUntilAsync(stream, 0, 0x0227);
        Assert.Equal(4108, BinaryPrimitives.ReadInt32LittleEndian(remaining.Body));
        Assert.Equal(0, remaining.Body[4]);

        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0048, [1, 2], sequence++), timeout.Token);
        Assert.Equal(new byte[] { 1, 1, 2 }, (await ReadUntilAsync(stream, 1, 0x0048)).Body);
        await SelectGate();
        await Select(4108);
        Assert.Equal(new byte[] { 0, 0xF6 }, (await ReadUntilAsync(stream, 1, 0x0010)).Body.Take(2));
        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0084, [], sequence++), timeout.Token);
        Assert.Equal((byte)1, (await ReadUntilAsync(stream, 1, 0x0084)).Body[0]);

        await using var checkDb = await OpenFixtureDatabaseAsync();
        await using var check = checkDb.CreateCommand();
        check.CommandText = "SELECT value FROM character_daily_counters WHERE counter_key LIKE 'battleship-gracia.entry.%';";
        Assert.Equal(1L, await check.ExecuteScalarAsync(timeout.Token));
        check.CommandText = "SELECT COUNT(*) FROM character_daily_counters WHERE counter_key LIKE 'battleship-gracia.clear.%';";
        Assert.Equal(0L, await check.ExecuteScalarAsync(timeout.Token));

        check.CommandText = """
            INSERT INTO character_daily_counters(character_id,counter_key,period,value)
                SELECT character_id,'battleship-gracia.clear.4108',NULL,1 FROM characters WHERE name='CarrierFixture';
            """;
        Assert.Equal(1, await check.ExecuteNonQueryAsync(timeout.Token));
        await SelectGate();
        await Select(4109);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 0x000F)).Body);
        Assert.Equal(4109, BinaryPrimitives.ReadInt32LittleEndian((await ReadUntilAsync(stream, 0, 0x001C)).Body));
        var deck = (await ReadUntilAsync(stream, 0, 0x001D)).Body;
        Assert.Equal(25528, BinaryPrimitives.ReadInt32LittleEndian(deck.AsSpan(14)));
        const int walkerCount = 4;
        const int objectSize = 5 * sizeof(int);
        Assert.True(deck.Length >= 3 + walkerCount * objectSize, "The deck start frame is missing its walker group.");
        using var walkers = new BinaryReader(new MemoryStream(deck, deck.Length - (3 + walkerCount * objectSize), 2 + walkerCount * objectSize));
        Assert.Equal(1, walkers.ReadByte());
        Assert.Equal(walkerCount, walkers.ReadByte());
        var positions = new HashSet<(int X, int Y)>();
        for (var i = 0; i < walkerCount; i++)
        {
            Assert.True(positions.Add((walkers.ReadInt32(), walkers.ReadInt32())));
            Assert.Equal(110021, walkers.ReadInt32());
            Assert.Equal(200, walkers.ReadInt32());
            Assert.Equal(0, walkers.ReadInt32());
        }

        async Task SelectGate()
        {
            await stream.WriteAsync(EncodeGameClientFrame(1, 0x000F, [0, 0], sequence++), timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 0x000F, maximumFrames: 512)).Body);
        }

        async Task Select(int dungeonId)
        {
            var body = new byte[15];
            BinaryPrimitives.WriteInt32LittleEndian(body, dungeonId);
            await stream.WriteAsync(EncodeGameClientFrame(1, 0x0010, body, sequence++), timeout.Token);
        }
    }

    private static IReadOnlyList<int> ReadEventIds(byte[] body)
    {
        using var reader = new BinaryReader(new MemoryStream(body));
        var count = reader.ReadUInt16();
        var ids = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            ids.Add(reader.ReadUInt16());
            _ = reader.ReadUInt32();
            SkipText();
            SkipText();
            if (reader.ReadByte() == 0) continue;
            _ = reader.ReadBytes(2);
            SkipText();
            SkipText();
            SkipText();
            _ = reader.ReadBytes(8);
            SkipText();
            SkipText();
            _ = reader.ReadByte();
        }
        return ids;

        void SkipText() => reader.BaseStream.Seek(reader.ReadInt32(), SeekOrigin.Current);
    }
}
