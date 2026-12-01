using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class CharacterSlotChangeWireTests
{
    private const ushort ChangeSlot = 0x0127;

    [PvfFact]
    public async Task Swaps_live_roster_positions_across_pages_and_selects_the_same_identity_after_relogin()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        using var owner = await ConnectAsync(host, "slot-owner", ct);
        using var peer = await ConnectAsync(host, "slot-peer", ct);

        for (var i = 0; i <= 16; i++)
            await owner.CreateCharacterAsync($"Page{i:00}", ct);
        await peer.CreateCharacterAsync("PeerSlot", ct);
        await host.ExecuteSqlAsync("""
            UPDATE characters SET slot_index = slot_index + 2 WHERE name LIKE 'Page%';
            INSERT INTO characters(account_id, name, slot_index, delete_flag)
            SELECT account_id, 'Retired', 2, 1 FROM characters WHERE name = 'Page00';
            """, ct);
        var before = await ReadRosterAsync(owner, ct);
        Assert.Equal((2, "Page00"), before[0]);
        Assert.Equal((18, "Page16"), before[16]);
        var zeroId = ReadCharacterField(host, "character_id", "Page00");

        var start = owner.Frames.Count();
        Assert.Equal([1], await RequestAsync(owner, Positions(0, 1), ct));
        var sequence = owner.LastOutboundSequence;
        await owner.SendAsync(ChangeSlot, Positions(0, 1), ct, sequence);
        await owner.FenceAsync(ct);
        Assert.Single(owner.Frames.Skip(start), frame => frame.Is(1, ChangeSlot));
        Assert.DoesNotContain(owner.Frames.Skip(start), frame => frame.Is(0, 2));
        Assert.Equal(3, ReadCharacterField(host, "slot_index", "Page00"));
        Assert.Equal(2, ReadCharacterField(host, "slot_index", "Page01"));

        Assert.Equal([1], await RequestAsync(owner, Positions(1, 16), ct));
        Assert.Equal([0, 0x13], await RequestAsync(peer, Positions(0, 1), ct));
        var expected = before.ToArray();
        expected[0] = (2, "Page01");
        expected[1] = (3, "Page16");
        expected[16] = (18, "Page00");
        Assert.Equal(expected, await ReadRosterAsync(owner, ct));
        Assert.Equal([(0, "PeerSlot")], await ReadRosterAsync(peer, ct));
        Assert.Equal(2, ReadCharacterField(host, "slot_index", "Retired"));
        Assert.Equal(zeroId, ReadCharacterField(host, "character_id", "Page00"));

        await owner.SelectCharacterAsync(ct, rosterIndex: 16);
        Assert.Equal(zeroId, owner.WireUserId);
        Assert.Equal([0, 0x13], await RequestAsync(owner, Positions(0, 1), ct));
        await owner.SendAsync(3, [], ct);
        await owner.ReadUntilAsync(frame => frame.Is(1, 3), ct);
        using var relogged = await ConnectAsync(host, "slot-owner", ct, register: false);
        Assert.Equal(expected, await ReadRosterAsync(relogged, ct));
        await relogged.SelectCharacterAsync(ct, rosterIndex: 16);
        Assert.Equal(zeroId, relogged.WireUserId);
    }

    [PvfFact]
    public async Task Rejects_unowned_or_invalid_positions_and_preserves_both_rows_when_the_write_fails()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        using var owner = await ConnectAsync(host, "slot-rollback", ct);
        await owner.CreateCharacterAsync("SlotOne", ct);
        await owner.CreateCharacterAsync("SlotTwo", ct);

        using var anonymous = await host.ConnectAsync("anonymous", ct);
        await anonymous.ReadUntilAsync(frame => frame.Is(0, 1), ct);
        Assert.Equal([0, 0x13], await RequestAsync(anonymous, Positions(0, 1), ct));

        var invalid = new byte[][]
        {
            Positions(0, 2), Positions(2, 0), Positions(0, 0), Positions(0, uint.MaxValue),
            Positions(0x10000, 1), Positions(0, 1)[..7], [.. Positions(0, 1), 0],
        };
        foreach (var request in invalid)
            Assert.Equal([0, 0x13], await RequestAsync(owner, request, ct));
        Assert.Equal([(0, "SlotOne"), (1, "SlotTwo")], await ReadRosterAsync(owner, ct));

        await host.ExecuteSqlAsync("""
            CREATE TRIGGER refuse_slot_exchange AFTER UPDATE OF slot_index ON characters
            WHEN OLD.name = 'SlotTwo'
            BEGIN SELECT RAISE(ABORT, 'test slot exchange failure'); END;
            """, ct);
        var start = owner.Frames.Count();
        await owner.SendAsync(ChangeSlot, Positions(0, 1), ct);
        await owner.ReadUntilClosedAsync(ct);
        Assert.DoesNotContain(owner.Frames.Skip(start), frame => frame.Is(1, ChangeSlot));
        Assert.Equal(0, ReadCharacterField(host, "slot_index", "SlotOne"));
        Assert.Equal(1, ReadCharacterField(host, "slot_index", "SlotTwo"));

        await host.ExecuteSqlAsync("DROP TRIGGER refuse_slot_exchange;", ct);
        using var relogged = await ConnectAsync(host, "slot-rollback", ct, register: false);
        Assert.Equal([1], await RequestAsync(relogged, Positions(0, 1), ct));
        Assert.Equal([(0, "SlotTwo"), (1, "SlotOne")], await ReadRosterAsync(relogged, ct));
    }

    private static async Task<WireClient> ConnectAsync(
        CharacterizationHost host, string login, CancellationToken ct, bool register = true)
    {
        var (member, ticket) = register
            ? await host.RegisterAndIssueTicketAsync(login, ct)
            : await host.IssueTicketAsync(login, ct);
        var client = await host.ConnectAsync(login, ct);
        try
        {
            await client.LoginAsync(member, ticket, ct);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static byte[] Positions(uint source, uint destination)
    {
        var body = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(body, source);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), destination);
        return body;
    }

    private static async Task<byte[]> RequestAsync(WireClient client, byte[] body, CancellationToken ct)
    {
        await client.SendAsync(ChangeSlot, body, ct);
        return (await client.ReadUntilAsync(frame => frame.Is(1, ChangeSlot), ct)).Body.ToArray();
    }

    private static async Task<(int Slot, string Name)[]> ReadRosterAsync(WireClient client, CancellationToken ct)
    {
        await client.SendAsync(8, [0xFF, 0xFF, 2], ct);
        var roster = await client.ReadUntilAsync(frame => frame.Is(0, 2) && frame.Body[0] == 2, ct);
        using var reader = new BinaryReader(new MemoryStream(roster.Body.ToArray()));
        reader.BaseStream.Position = 16; // Subtype 2 header before entry count.
        var entries = new (int Slot, string Name)[reader.ReadUInt16()];
        for (var i = 0; i < entries.Length; i++)
        {
            var slot = reader.ReadUInt16();
            var name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            entries[i] = (slot, name);
            reader.BaseStream.Position += 15; // Flags, job, grow type, level and progress.
            var appearances = reader.ReadByte();
            reader.BaseStream.Position += appearances * 23 + 36;
        }
        Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);
        await client.FenceAsync(ct);
        return entries;
    }

    private static int ReadCharacterField(CharacterizationHost host, string column, string name)
    {
        using var connection = new SqliteConnection($"Data Source={host.DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {column} FROM characters WHERE name = @name;";
        command.Parameters.AddWithValue("@name", name);
        return checked((int)Assert.IsType<long>(command.ExecuteScalar()));
    }
}
