using System.Buffers.Binary;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class EquipmentUpgradeWireTests
{
    private const int Weapon = 101010339;
    private const short WeaponSlot = 60;
    private const short PortableWeaponSlot = 59;
    private const short FixedTicketSlot = 110;
    private const short LuckyTicketSlot = 111;
    private const short FixedForgeTicketSlot = 112;
    private const short LuckyForgeTicketSlot = 113;
    private const short PortableForgeSlot = 114;
    private const short RandomForgeSlot = 115;
    private const short ForgeMaterialSlot = 170;
    private const int Gold = 100_000;

    [PvfFact]
    public async Task Supported_upgrades_and_unsettled_variants_leave_consistent_assets_on_reconnect()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        long originalUid;
        byte randomLevel;
        using (var client = await server.EnterWorldAsync("upgrades", "upgrade-wire", "Cupon", ct,
            () => SeedAsync(server, ct)))
        {
            originalUid = await WeaponUidAsync(server, ct);
            var fixedTicket = ReinforcementRequest(0, FixedTicketSlot);
            var fixedTicketSequence = checked((ushort)(client.LastOutboundSequence + 1));
            var response = await RequestAsync(client, 0x0050, fixedTicket, ct);
            Assert.Equal(new byte[] { 1, 0, 110, 0, 1, 0, 0, 0, 0xFF, 0xFF, 0, 3, 0, 12, 0, 60, 0, 0xFF, 0xFF },
                Assert.Single(response, frame => frame.Is(1, 0x0050)).Body.ToArray());
            Assert.Contains(response, frame => frame.Is(0, 0x000E));
            await RequestAsync(client, 0x0050, fixedTicket, ct, fixedTicketSequence);

            await AssertRefusedAsync(client, 0x0050, ReinforcementRequest(5, LuckyTicketSlot), 0x17, ct);
            await AssertRefusedAsync(client, 0x01B7, ForgingRequest(1, FixedForgeTicketSlot), 0x0D, ct);
            await AssertRefusedAsync(client, 0x01B7, ForgingRequest(2, LuckyForgeTicketSlot), 0x0D, ct);

            var forging = ForgingRequest(0, ForgeMaterialSlot);
            var forgingSequence = checked((ushort)(client.LastOutboundSequence + 1));
            response = await RequestAsync(client, 0x01B7, forging, ct);
            Assert.Equal(new byte[] { 1, 170, 0, 11, 0, 0, 0, 0, 0, 1, 0, 60, 0 },
                Assert.Single(response, frame => frame.Is(1, 0x01B7)).Body.ToArray());
            Assert.Contains(response, frame => frame.Is(0, 0x000E));
            await RequestAsync(client, 0x01B7, forging, ct, forgingSequence);

            var fixedForge = ForgingRequest(0, FixedForgeTicketSlot);
            var fixedForgeSequence = checked((ushort)(client.LastOutboundSequence + 1));
            response = await RequestAsync(client, 0x01B7, fixedForge, ct);
            Assert.Equal(new byte[] { 1, 112, 0, 1, 0, 0, 0, 1, 0, 7, 0, 60, 0 },
                Assert.Single(response, frame => frame.Is(1, 0x01B7)).Body.ToArray());
            await RequestAsync(client, 0x01B7, fixedForge, ct, fixedForgeSequence);

            response = await RequestAsync(client, 0x01B7, ForgingRequest(0, PortableForgeSlot, PortableWeaponSlot), ct);
            Assert.Equal(new byte[] { 1, 114, 0, 1, 0, 0, 0, 0, 0, 1, 0, 59, 0 },
                Assert.Single(response, frame => frame.Is(1, 0x01B7)).Body.ToArray());
            await AssertRefusedAsync(client, 0x01B7, ForgingRequest(0, RandomForgeSlot), 0x16, ct);
            response = await RequestAsync(client, 0x01B7, ForgingRequest(1, RandomForgeSlot), ct);
            var randomAck = Assert.Single(response, frame => frame.Is(1, 0x01B7)).Body.ToArray();
            Assert.Equal(13, randomAck.Length);
            randomLevel = randomAck[9];
            Assert.InRange(randomLevel, (byte)3, (byte)6);
            Assert.Equal(new byte[] { 1, 115, 0, 1, 0, 0, 0, 7, 0, randomLevel, 0, 60, 0 }, randomAck);
            await client.SendAsync(0x0007, [], ct);
            await client.FenceAsync(ct);
        }

        var (mId, ticket) = await server.IssueTicketAsync("upgrade-wire", ct);
        using var reconnect = await server.ConnectAsync("reconnect", ct);
        await reconnect.LoginAsync(mId, ticket, ct);
        await reconnect.SelectCharacterAsync(ct);
        var main = Assert.Single(reconnect.Frames, frame => frame.Is(0, 0x000D) && frame.Body[0] == 0);
        var weapon = MainEntry(main, WeaponSlot);
        Assert.Equal(Weapon, BinaryPrimitives.ReadInt32LittleEndian(weapon.AsSpan(2)));
        Assert.Equal(12, weapon[0x0A] & 0x1F);
        Assert.Equal(randomLevel, weapon[0x4A]);
        Assert.Equal(1, MainEntry(main, PortableWeaponSlot)[0x4A]);
        Assert.Equal(originalUid, await WeaponUidAsync(server, ct));
        Assert.Equal(Gold, EntryCount(main, 0));
        Assert.Equal(1, EntryCount(main, FixedTicketSlot));
        Assert.Equal(2, EntryCount(main, LuckyTicketSlot));
        Assert.Equal(1, EntryCount(main, FixedForgeTicketSlot));
        Assert.Equal(2, EntryCount(main, LuckyForgeTicketSlot));
        Assert.Equal(1, EntryCount(main, PortableForgeSlot));
        Assert.Equal(1, EntryCount(main, RandomForgeSlot));
        Assert.Equal(11, EntryCount(main, ForgeMaterialSlot));
    }

    private static byte[] ReinforcementRequest(byte method, short materialSlot)
    {
        var body = new byte[17];
        body[0] = method;
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), WeaponSlot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), Weapon);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(8), materialSlot);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(10), -1);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), 1);
        body[16] = (byte)'K';
        return body;
    }

    private static byte[] ForgingRequest(byte variant, short materialSlot, short targetSlot = WeaponSlot)
    {
        var body = new byte[15];
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(1), targetSlot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(3), Weapon);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(7), materialSlot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(9), 1);
        body[13] = (byte)'K';
        body[14] = variant;
        return body;
    }

    private static async Task<WireFrame[]> RequestAsync(WireClient client, ushort type, byte[] body,
        CancellationToken ct, ushort? replaySequence = null)
    {
        var count = client.Frames.Count();
        await client.SendAsync(type, body, ct, replaySequence);
        await client.FenceAsync(ct);
        return client.Frames.Skip(count).Where(frame => !frame.Is(1, WireClient.FenceType)).ToArray();
    }

    private static async Task AssertRefusedAsync(WireClient client, ushort type, byte[] body, byte reason,
        CancellationToken ct)
    {
        var frame = Assert.Single(await RequestAsync(client, type, body, ct));
        Assert.True(frame.Is(1, type));
        Assert.Equal(new byte[] { 0, reason }, frame.Body.ToArray());
    }

    private static Task SeedAsync(CharacterizationHost server, CancellationToken ct) => server.ExecuteSqlAsync(
        $"""
        UPDATE character_stats SET carried_gold={Gold} WHERE character_id=1;
        {SeedSlot(WeaponSlot, Weapon, 1, equipment: true)}
        {SeedSlot(PortableWeaponSlot, Weapon, 1, equipment: true)}
        {SeedSlot(FixedTicketSlot, 7275, 2)}
        {SeedSlot(LuckyTicketSlot, 10007406, 2)}
        {SeedSlot(FixedForgeTicketSlot, 10008378, 2)}
        {SeedSlot(LuckyForgeTicketSlot, 10007408, 2)}
        {SeedSlot(PortableForgeSlot, 10003912, 2)}
        {SeedSlot(RandomForgeSlot, 2683049, 2)}
        {SeedSlot(ForgeMaterialSlot, 3326, 50)}
        """, ct);

    private static string SeedSlot(short slot, int item, int count, bool equipment = false)
    {
        // These pre-existing items enter through the ordinary character selection load.
        var core = new byte[82];
        core[0] = equipment ? (byte)1 : (byte)2;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), item);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), equipment ? 0 : count);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(21), -1);
        core[66] = 0xFF;
        if (equipment)
        {
            core[9] = 3;
            BinaryPrimitives.WriteUInt16LittleEndian(core.AsSpan(10), 45);
        }
        var kind = equipment ? "world" : "template";
        var id = equipment ? "last_insert_rowid()" : item.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"""
            INSERT INTO items(item_core) VALUES (X'{Convert.ToHexString(core)}');
            INSERT INTO item_slots(owner_scope, owner_id, list_type, slot_index, kind, id, core_uid, count)
            VALUES ('character', 1, 0, {slot}, '{kind}', {id}, last_insert_rowid(), {count});
            """;
    }

    private static async Task<long> WeaponUidAsync(CharacterizationHost server, CancellationToken ct)
    {
        await using var connection = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT core_uid FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND list_type=0 AND slot_index={WeaponSlot}";
        return Assert.IsType<long>(await command.ExecuteScalarAsync(ct));
    }

    private static int EntryCount(WireFrame main, short slot) =>
        BinaryPrimitives.ReadInt32LittleEndian(MainEntry(main, slot).AsSpan(6));

    private static byte[] MainEntry(WireFrame main, short slot)
    {
        const int entrySize = 101;
        var items = main.Body[5..];
        for (var offset = 0; offset + entrySize <= items.Length; offset += entrySize)
        {
            if (BinaryPrimitives.ReadInt16LittleEndian(items[offset..]) == slot)
                return items.Slice(offset, entrySize).ToArray();
        }
        throw new InvalidDataException($"Main inventory snapshot omitted slot {slot}.");
    }
}
