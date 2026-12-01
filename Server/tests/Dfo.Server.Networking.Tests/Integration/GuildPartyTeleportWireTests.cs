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
    public async Task Aura_requires_the_current_teammate_to_accept_and_preserves_guild_uses()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new TeleportClock();
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions { Clock = clock }, ct);
        var core = new byte[82];
        core[0] = 8;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), 101590324);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), 50001);
        var (first, second) = await TwoPlayersInTownAsync(server, ct, () => server.ExecuteSqlAsync($"""
            INSERT OR IGNORE INTO items(item_uid,item_core,avatar_expire_date,avatar_clear_id,avatar_jewel_socket,
                avatar_color1,avatar_color2,avatar_delete_date)
            VALUES(50001,X'{Convert.ToHexString(core)}',0,0,zeroblob(30),0,0,0);
            INSERT OR IGNORE INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                SELECT 'character',character_id,3,9,'world',50001,50001,1 FROM characters WHERE name='Leader';
            """, ct));
        using var leader = first;
        using var member = second;
        using var outsider = await server.EnterWorldAsync("outsider", "outsider-player", "Outsider", ct);
        await FormPartyAsync(leader, member, ct);
        await server.ExecuteSqlAsync("""
            INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(1,'Iris','iris','',0);
            INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at,member_rank)
                SELECT character_id,1,1,0,2 FROM characters WHERE name='Leader';
            INSERT INTO guild_contents(guild_id,kind,product_id,value,remaining_uses) VALUES(1,7,13,10,10);
            """, ct);

        var auraBody = Convert.FromHexString("010288030F010501");
        var attemptStart = leader.Frames.Count();
        var memberAttemptStart = member.Frames.Count();
        await leader.SendAsync(0x01B3, auraBody, ct);
        await FenceAllAsync(ct, leader, member);
        await member.SendAsync(0x01B4, [0], ct);
        await FenceAllAsync(ct, member, leader);
        Assert.Contains(leader.Frames.Skip(attemptStart), frame => frame.Is(0, 0x017A) && frame.Body[1] == 2);
        Assert.Contains(member.Frames.Skip(memberAttemptStart), frame => frame.Is(0, 0x017A) && frame.Body[1] == 2);
        Assert.DoesNotContain(leader.Frames.Skip(attemptStart), frame => frame.Is(0, 0x0017));

        attemptStart = leader.Frames.Count();
        memberAttemptStart = member.Frames.Count();
        await leader.SendAsync(0x01B3, auraBody, ct);
        await FenceAllAsync(ct, leader, member);
        clock.Advance(TimeSpan.FromSeconds(11));
        await member.SendAsync(0x01B4, [1], ct);
        await FenceAllAsync(ct, member, leader);
        Assert.Contains(leader.Frames.Skip(attemptStart), frame => frame.Is(0, 0x017A) && frame.Body[1] == 3);
        Assert.Contains(member.Frames.Skip(memberAttemptStart), frame => frame.Is(0, 0x017A) && frame.Body[1] == 3);
        Assert.DoesNotContain(leader.Frames.Skip(attemptStart), frame => frame.Is(0, 0x0017));

        var leaderStart = leader.Frames.Count();
        var memberStart = member.Frames.Count();
        var outsiderStart = outsider.Frames.Count();
        await leader.SendAsync(0x01B3, auraBody, ct);
        await FenceAllAsync(ct, leader, member, outsider);
        Assert.Collection(leader.Frames.Skip(leaderStart).Where(frame => frame.Is(1, 0x01B3) || frame.Is(0, 0x017A)),
            ack =>
            {
                Assert.True(ack.Is(1, 0x01B3));
                Assert.Equal(1, ack.Body[0]);
            },
            status => Assert.True(status.Is(0, 0x017A)));
        AssertPending(leader, leaderStart);
        AssertPending(member, memberStart);
        Assert.DoesNotContain(outsider.Frames.Skip(outsiderStart), frame => frame.Is(0, 0x017A));

        await outsider.SendAsync(0x01B4, [1], ct);
        await member.SendAsync(0x01B4, [1], ct, replaySequence: member.LastOutboundSequence);
        await FenceAllAsync(ct, outsider, member, leader);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), frame => frame.Is(0, 0x0017));

        await member.SendAsync(0x01B4, [1], ct);
        var confirmation = member.LastOutboundSequence;
        await FenceAllAsync(ct, member, leader);
        AssertCompletion(leader, leaderStart);
        AssertCompletion(member, memberStart);
        Assert.DoesNotContain(outsider.Frames.Skip(outsiderStart), frame => frame.Is(0, 0x017A));
        memberStart = member.Frames.Count();
        await member.SendAsync(0x01B4, [1], ct, replaySequence: confirmation);
        await FenceAllAsync(ct, member, leader);
        Assert.DoesNotContain(member.Frames.Skip(memberStart), frame => frame.Is(0, 0x0017) || frame.Is(0, 0x017A));

        leaderStart = leader.Frames.Count();
        await leader.SendAsync(0x01B3, Convert.FromHexString("01013E07FF000501"), ct);
        await FenceAllAsync(ct, leader, member);
        Assert.Equal(0, Assert.Single(leader.Frames.Skip(leaderStart), frame => frame.Is(1, 0x01B3)).Body[0]);
        Assert.DoesNotContain(leader.Frames.Skip(leaderStart), frame => frame.Is(0, 0x017A) || frame.Is(0, 0x0017));

        await using var database = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
        await database.OpenAsync(ct);
        await using var query = database.CreateCommand();
        query.CommandText = "SELECT remaining_uses FROM guild_contents WHERE guild_id=1 AND kind=7";
        Assert.Equal(10L, Assert.IsType<long>(await query.ExecuteScalarAsync(ct)));

        static void AssertPending(WireClient client, int start)
        {
            var status = Assert.Single(client.Frames.Skip(start), frame => frame.Is(0, 0x017A));
            Assert.Equal(30, status.Body.Length);
            Assert.Equal(new byte[] { 1, 0, 1 }, status.Body[..3].ToArray());
            Assert.DoesNotContain(client.Frames.Skip(start), frame => frame.Is(0, 0x0017));
        }

        static void AssertCompletion(WireClient client, int start)
        {
            static bool IsCompleted(WireFrame frame) => frame.Is(0, 0x017A) && frame.Body[1] == 1;
            Assert.Collection(client.Frames.Skip(start).Where(frame => IsCompleted(frame) || OwnArrival(frame, client)),
                status => Assert.True(IsCompleted(status)),
                arrival => Assert.True(OwnArrival(arrival, client)));
        }
    }

    [PvfFact]
    public async Task Missing_aura_and_unsolicited_confirmations_leave_guild_travel_available()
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

    private static bool OwnArrival(WireFrame frame, WireClient client) =>
        frame.Is(0, 0x0017) && frame.Body.Length >= 4
        && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == client.WireUserId
        && frame.Body[2] == 1 && frame.Body[3] == 2;

    private sealed class TeleportClock : TimeProvider
    {
        private long seconds;

        public override DateTimeOffset GetUtcNow() =>
            CharacterizationHost.Now.AddSeconds(Interlocked.Read(ref seconds));

        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref seconds, (long)elapsed.TotalSeconds);
    }
}
