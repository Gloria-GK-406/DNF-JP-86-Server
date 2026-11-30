using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Dfo.Server.Host.Tests;

internal sealed partial class EndToEndHostHarness
{
    public async Task VerifyGuildRepresentativeAsync()
    {
        const string login = "guild-rep-player";
        using var actor = await OpenGuildRepresentativePlayerAsync(login, register: true);
        using var leader = await OpenGuildRepresentativePlayerAsync("guild-rep-leader", register: true, otherChannel: true);
        var stream = actor.GetStream();
        var observer = leader.GetStream();
        await CreateGuildFixtureCharactersAsync(stream, "RepFirst", "RepSecond", "RepThird", "RepElse");
        await CreateGuildFixtureCharactersAsync(observer, "RepLeader");
        await SeedRepresentativeGuildsAsync();
        await SelectGuildFixtureCharacterAsync(stream, index: 0, sequence: 5);
        await SelectGuildFixtureCharacterAsync(observer, index: 0, sequence: 2);
        CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(stream, 0x0043, 6), "RepFirst");

        await VerifyRepresentativeReplyAsync(stream, 7, EncodeDStrings("RepLeader"), [0, 0x22]);
        await VerifyRepresentativeReplyAsync(stream, 8, EncodeDStrings("RepElse"), [0, 0x22]);
        await VerifyRepresentativeReplyAsync(stream, 9, EncodeDStrings("RepMissing"), [0, 0x16]);
        await VerifyRepresentativeReplyAsync(stream, 10, [5, 0, 0, 0, 0x41], [0, 0x16]);
        CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(stream, 0x008C, 11), "RepFirst", all: true);

        await VerifyRepresentativeReplyAsync(stream, 12, EncodeDStrings("RepSecond"), [1]);
        CheckGuildRepresentatives((await ReadUntilAsync(observer, 1, 0x008C)).Body, "RepSecond", all: true);
        CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(stream, 0x008C, 13), "RepSecond", all: true);
        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0329, EncodeDStrings("RepFirst"), sequence: 12), timeout.Token);
        CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(stream, 0x0043, 14), "RepSecond");
        await ExitGuildFixtureAsync(stream, 15);

        using (var reconnected = await OpenGuildRepresentativePlayerAsync(login, register: false))
        {
            var next = reconnected.GetStream();
            await SelectGuildFixtureCharacterAsync(next, index: 0, sequence: 1);
            CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(next, 0x0043, 2), "RepSecond");
            await VerifyRepresentativeReplyAsync(next, 3, EncodeDStrings("RepFirst"), [1]);
            CheckGuildRepresentatives((await ReadUntilAsync(observer, 1, 0x008C)).Body, "RepFirst", all: true);
            CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(next, 0x008C, 4), "RepFirst", all: true);

            // The native handoff dialog sends both requests without waiting for the first reply.
            byte[] handoff = [.. EncodeGameClientFrame(1, 0x0329, EncodeDStrings("RepThird"), sequence: 5),
                .. EncodeGameClientFrame(1, 0x0099, new byte[4], sequence: 6)];
            await next.WriteAsync(handoff, timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(next, 1, 0x0329)).Body);
            byte[] departed = [1, 1, .. EncodeDStrings("Iris", "RepFirst")];
            Assert.Equal(departed, (await ReadUntilAsync(next, 1, 0x0099)).Body);
            CheckGuildRepresentatives((await ReadUntilAsync(observer, 1, 0x008C)).Body, "RepThird", all: true);
            CheckGuildRepresentatives((await ReadUntilAsync(observer, 1, 0x008C)).Body, "RepThird", all: true, firstLeft: true);
            Assert.Equal(new byte[] { 0, 0 }, await RequestGuildFixtureRosterAsync(next, 0x0043, 7));
            await ExitGuildFixtureAsync(next, 8);
        }

        using var successor = await OpenGuildRepresentativePlayerAsync(login, register: false);
        var successorStream = successor.GetStream();
        await SelectGuildFixtureCharacterAsync(successorStream, index: 2, sequence: 1);
        CheckGuildRepresentatives(await RequestGuildFixtureRosterAsync(successorStream, 0x0043, 2), "RepThird", firstLeft: true);
        // Representative status does not grant leadership or replace existing withdrawal rules.
        await observer.WriteAsync(EncodeGameClientFrame(1, 0x0099, new byte[4], sequence: 3), timeout.Token);
        Assert.Equal(new byte[] { 0, 0x22 }, (await ReadUntilAsync(observer, 1, 0x0099)).Body);
        await successorStream.WriteAsync(EncodeGameClientFrame(1, 0x0099, new byte[4], sequence: 3), timeout.Token);
        Assert.Equal((byte)1, (await ReadUntilAsync(successorStream, 1, 0x0099)).Body[0]);
        CheckGuildRepresentatives((await ReadUntilAsync(observer, 1, 0x008C)).Body, "RepSecond",
            all: true, firstLeft: true, thirdLeft: true);
    }

    private async Task SeedRepresentativeGuildsAsync()
    {
        await using (var database = await OpenFixtureDatabaseAsync())
        await using (var seed = database.CreateCommand())
        {
            seed.CommandText = """
                INSERT INTO guilds(guild_id,name,name_key,promotion,level,created_at)
                VALUES(1,'Iris','IRIS','',1,0),(2,'Violet','VIOLET','',1,0);
                INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at)
                SELECT character_id,CASE WHEN name='RepElse' THEN 2 ELSE 1 END,name IN ('RepLeader','RepElse'),0
                FROM characters WHERE name IN ('RepFirst','RepSecond','RepThird','RepElse','RepLeader');
                """;
            Assert.Equal(7, await seed.ExecuteNonQueryAsync(timeout.Token));
        }
    }

    private async Task CreateGuildFixtureCharactersAsync(NetworkStream stream, params string[] names)
    {
        ushort sequence = 1;
        foreach (var name in names)
        {
            await stream.WriteAsync(EncodeGameClientFrame(1, 5, [0, .. EncodeDStrings(name), 0], sequence++), timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);
        }
    }

    private async Task SelectGuildFixtureCharacterAsync(NetworkStream stream, byte index, ushort sequence)
    {
        await stream.WriteAsync(EncodeGameClientFrame(1, 4, [index, 0], sequence), timeout.Token);
        Assert.Equal((byte)1, (await ReadUntilAsync(stream, 1, 4)).Body[0]);
        // Drain the world-entry inventory burst before issuing guild requests.
        _ = await ReadUntilAsync(stream, 0, 0x00FB, maximumFrames: 512);
    }

    private async Task VerifyRepresentativeReplyAsync(NetworkStream stream, ushort sequence, byte[] payload, byte[] expected)
    {
        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0329, payload, sequence), timeout.Token);
        Assert.Equal(expected, (await ReadUntilAsync(stream, 1, 0x0329)).Body);
    }

    private async Task<byte[]> RequestGuildFixtureRosterAsync(NetworkStream stream, ushort type, ushort sequence)
    {
        await stream.WriteAsync(EncodeGameClientFrame(1, type, type == 0x008C ? new byte[4] : [], sequence), timeout.Token);
        return (await ReadUntilAsync(stream, 1, type)).Body;
    }

    private async Task ExitGuildFixtureAsync(NetworkStream stream, ushort sequence)
    {
        await stream.WriteAsync(EncodeGameClientFrame(1, 3, [0], sequence), timeout.Token);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 3)).Body);
    }

    private static void CheckGuildRepresentatives(byte[] body, string representative, bool all = false,
        bool firstLeft = false, bool thirdLeft = false)
    {
        using var reader = new BinaryReader(new MemoryStream(body));
        Assert.Equal(1, reader.ReadByte());
        Assert.Equal(1u, reader.ReadUInt32());
        Assert.Equal("RepLeader", ReadText());
        _ = reader.ReadUInt32();
        var count = reader.ReadUInt16();
        Assert.Equal(count, reader.ReadUInt16());
        var expectedMembers = new HashSet<string> { "RepLeader", "RepSecond" };
        if (!firstLeft) expectedMembers.Add("RepFirst");
        if (!thirdLeft) expectedMembers.Add("RepThird");
        Assert.Equal(expectedMembers.Count, count);

        for (var i = 0; i < count; i++)
        {
            _ = reader.ReadUInt32();
            var name = ReadText();
            Assert.True(expectedMembers.Remove(name), $"Unexpected guild member: {name}.");
            _ = ReadText(); // Memo.
            _ = reader.ReadUInt16(); // Level.
            _ = reader.ReadBytes(6); // Job, grow type, server, channel and display flags.
            Assert.Equal(name == "RepLeader" ? 1 : 4, reader.ReadByte());
            _ = reader.ReadUInt32(); // Offline time.
            _ = reader.ReadUInt32(); // Account.
            Assert.Equal(name == "RepLeader" || name == representative, reader.ReadBoolean());
            _ = ReadText(); // Account label.
        }
        if (all)
            Assert.Equal(0u, reader.ReadUInt32());
        Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);

        string ReadText() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    }

    private async Task<TcpClient> OpenGuildRepresentativePlayerAsync(string loginId, bool register, bool otherChannel = false)
    {
        const string password = "guild representative fixture password";
        if (register)
        {
            using var registration = await http.PostAsJsonAsync(GateProbe.Register, new { loginId, password }, timeout.Token);
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        }
        using var response = await http.PostAsJsonAsync(GateProbe.Login, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(timeout.Token));
        return await LoginGameAsync(new(GameHost, AdvertisedGamePort + (otherChannel ? 1 : 0)), json.RootElement.GetProperty("mId").GetString()!,
            json.RootElement.GetProperty("ticket").GetString()!);
    }
}
