using System.Buffers.Binary;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class GuildPartyTeleportWireTests
{
    [PvfFact]
    public async Task Unsupported_aura_and_unsolicited_confirmations_leave_guild_travel_available()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        var (first, second) = await TwoPlayersInTownAsync(server, ct);
        using var leader = first;
        using var member = second;
        using var outsider = await server.EnterWorldAsync("outsider", "outsider-player", "Outsider", ct);
        await FormPartyAsync(leader, member, ct);

        // Seed the purchased entitlement in the private database. This scenario exercises its use.
        await server.ExecuteSqlAsync("""
            INSERT INTO guilds(guild_id, name, name_key, promotion, created_at) VALUES(1, 'Iris', 'iris', '', 0);
            INSERT INTO guild_members(character_id, guild_id, is_leader, joined_at, member_rank)
                SELECT character_id, 1, name = 'Leader', 0, CASE name WHEN 'Leader' THEN 2 ELSE 4 END
                FROM characters WHERE name IN ('Leader', 'Member');
            INSERT INTO guild_contents(guild_id, kind, product_id, value, remaining_uses) VALUES(1, 7, 13, 10, 10);
            """, ct);

        var originalPositions = await PositionsAsync();
        var auraBody = Convert.FromHexString("0E0188030F010501");
        var guildBody = Convert.FromHexString("010288030F010502");
        var auraAtGuildDestination = guildBody.ToArray();
        auraAtGuildDestination[^1] = 1;
        var leaderStart = leader.Frames.Count();
        var memberStart = member.Frames.Count();
        var outsiderStart = outsider.Frames.Count();
        await leader.SendAsync(0x01B3, auraBody, ct);
        await leader.SendAsync(0x01B3, auraAtGuildDestination, ct);
        await FenceAllAsync(ct, leader, member, outsider);
        var refusals = leader.Frames.Skip(leaderStart).Where(frame => frame.Is(1, 0x01B3)).ToArray();
        Assert.Equal(2, refusals.Length);
        Assert.All(refusals, frame => Assert.Equal((byte)0, frame.Body[0]));

        await member.SendAsync(0x01B4, [1], ct);
        await outsider.SendAsync(0x01B4, [1], ct);
        await member.SendAsync(0x01B4, [1], ct, replaySequence: member.LastOutboundSequence);
        await FenceAllAsync(ct, member, outsider, leader);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart)
            .Concat(member.Frames.Skip(memberStart)).Concat(outsider.Frames.Skip(outsiderStart)),
            frame => frame.Is(0, 0x017A) || frame.Is(0, 0x017C) || frame.Is(0, 0x0017) || frame.Is(1, 0x01B4));
        Assert.Equal(originalPositions, await PositionsAsync());
        Assert.Equal(10L, await UsesAsync());

        leaderStart = leader.Frames.Count();
        memberStart = member.Frames.Count();
        await leader.SendAsync(0x01B3, guildBody, ct);
        var guildSequence = leader.LastOutboundSequence;
        await FenceAllAsync(ct, leader, member, outsider);
        Assert.Equal(new byte[] { 1 }, Assert.Single(leader.Frames.Skip(leaderStart), frame => frame.Is(1, 0x01B3)).Body.ToArray());
        Assert.Contains(leader.Frames.Skip(leaderStart), frame => OwnArrival(frame, leader));
        Assert.Contains(member.Frames.Skip(memberStart), frame => OwnArrival(frame, member));
        var movedPositions = await PositionsAsync();
        Assert.Equal(new[] { (1, 2), (1, 2), originalPositions[2] }, movedPositions);
        Assert.Equal(9L, await UsesAsync());

        leaderStart = leader.Frames.Count();
        await leader.SendAsync(0x01B3, guildBody, ct, replaySequence: guildSequence);
        await FenceAllAsync(ct, leader, member);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), frame => frame.Is(1, 0x01B3));
        Assert.Equal(movedPositions, await PositionsAsync());
        Assert.Equal(9L, await UsesAsync());

        static bool OwnArrival(WireFrame frame, WireClient client) =>
            frame.Is(0, 0x0017) && frame.Body.Length >= 4
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == client.WireUserId
            && frame.Body[2] == 1 && frame.Body[3] == 2;

        async Task<(int Town, int Area)[]> PositionsAsync()
        {
            await using var database = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
            await database.OpenAsync(ct);
            await using var query = database.CreateCommand();
            query.CommandText = "SELECT town_id, area_id FROM characters ORDER BY name";
            await using var rows = await query.ExecuteReaderAsync(ct);
            var positions = new List<(int, int)>();
            while (await rows.ReadAsync(ct))
                positions.Add((rows.GetInt32(0), rows.GetInt32(1)));
            return positions.ToArray();
        }

        async Task<long> UsesAsync()
        {
            await using var database = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
            await database.OpenAsync(ct);
            await using var query = database.CreateCommand();
            query.CommandText = "SELECT remaining_uses FROM guild_contents WHERE guild_id=1 AND kind=7";
            return Assert.IsType<long>(await query.ExecuteScalarAsync(ct));
        }
    }
}
