using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class GrowthCapsuleWireTests
{
    private const ushort Claim = 0x025B;
    private const uint Threshold = 11_691_495;
    private const int Capsule = 10147584;

    [PvfFact]
    public async Task Account_progress_and_claim_survive_replay_full_inventory_and_relogin()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        await host.ExecuteSqlAsync("""
            INSERT INTO initialization_settings(kind,revision,input,updated_at,updated_by)
            VALUES('character',1,'{"Level":86,"PersonalCargoLevel":8,"Items":[]}',0,'GrowthCapsuleWireTests');
            """, ct);
        var (member, ticket) = await host.RegisterAndIssueTicketAsync("growth-capsule", ct);
        using var first = await host.ConnectAsync("growth capsule player", ct);
        await first.LoginAsync(member, ticket, ct);
        await first.CreateCharacterAsync("CapsuleOne", ct);
        await first.CreateCharacterAsync("CapsuleTwo", ct);
        await first.CreateCharacterAsync("CapsuleBelow", ct);
        var scale = host.Services.GetRequiredService<IExperienceRuleService>().CharacterScale();
        await host.ExecuteSqlAsync($"UPDATE characters SET level=85, exp={scale.ExperienceForLevel(85)} WHERE name='CapsuleBelow';", ct);

        await host.ExecuteSqlAsync($"UPDATE accounts SET growth_capsule_exp={Threshold - 1}, honor_exp=12345;", ct);
        await first.SelectCharacterAsync(ct);
        Assert.DoesNotContain(first.Frames, frame => frame.Is(0, 0x0025));
        await AssertTownEntryGaugeAsync(first, Threshold - 1, scale.ExperienceForLevel(86), ct);

        var beforeRepeat = first.Frames.Count();
        await ReportTownPositionAsync(first, ct);
        Assert.Contains(first.Frames.Skip(beforeRepeat), frame => frame.Is(0, 0x0016));
        Assert.DoesNotContain(first.Frames.Skip(beforeRepeat), frame => frame.Is(0, 0x0025));

        Assert.Equal(new ushort[] { Claim, 0x0025 }, await ClaimAsync(first, ct));
        Assert.Equal(new byte[] { 0, 0x16 }, first.Frames.Last(frame => frame.Is(1, Claim)).Body.ToArray());
        Assert.Equal(Threshold - 1, Gauge(first.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(0, CapsuleCount(host, "CapsuleOne"));

        await host.ExecuteSqlAsync($"UPDATE accounts SET growth_capsule_exp={Threshold};", ct);
        Assert.Equal(new ushort[] { Claim, 0x0025 }, await ClaimAsync(first, ct, [0]));
        Assert.Equal(Threshold, Gauge(first.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(0, CapsuleCount(host, "CapsuleOne"));

        Assert.Equal(new ushort[] { Claim, 0x000E, 0x0025 }, await ClaimAsync(first, ct));
        Assert.Equal(Convert.FromHexString("01000000000000D79A0001000000"),
            first.Frames.Last(frame => frame.Is(1, Claim)).Body.ToArray());
        Assert.Equal(0u, Gauge(first.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(1, CapsuleCount(host, "CapsuleOne"));
        Assert.Equal(12345, Scalar(host, "SELECT honor_exp FROM accounts;"));

        var seen = first.Frames.Count();
        await first.SendAsync(Claim, [], ct, checked((ushort)(first.LastOutboundSequence - 1)));
        await first.FenceAsync(ct);
        Assert.DoesNotContain(first.Frames.Skip(seen), frame => frame.Is(1, Claim));
        Assert.Equal(0u, Gauge(first.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(new ushort[] { Claim, 0x0025 }, await ClaimAsync(first, ct));
        Assert.Equal(1, CapsuleCount(host, "CapsuleOne"));

        await first.SendAsync(0x0007, [], ct);
        await first.FenceAsync(ct);
        var beforeSwitch = first.Frames.Count();
        await first.SelectCharacterAsync(ct, rosterIndex: 1);
        Assert.DoesNotContain(first.Frames.Skip(beforeSwitch), frame => frame.Is(0, 0x0025));
        await AssertTownEntryGaugeAsync(first, 0, scale.ExperienceForLevel(86), ct);
        Assert.Equal(0, CapsuleCount(host, "CapsuleTwo"));
        Assert.Equal(Scalar(host, "SELECT character_id FROM characters WHERE name='CapsuleTwo';"), first.WireUserId);

        await host.ExecuteSqlAsync($"UPDATE accounts SET growth_capsule_exp={Threshold};", ct);
        await FillRewardSlotsAsync(host, ct);
        var packedCount = CapsuleCount(host, "CapsuleTwo");
        Assert.True(packedCount > 0);
        Assert.Equal(new ushort[] { Claim, 0x0025 }, await ClaimAsync(first, ct));
        Assert.Equal(new byte[] { 0, 0 }, first.Frames.Last(frame => frame.Is(1, Claim)).Body.ToArray());
        Assert.Equal(Threshold, Gauge(first.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(packedCount, CapsuleCount(host, "CapsuleTwo"));
        Assert.Equal(0, Scalar(host, $"SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id={Capsule};"));
        Assert.Equal(Threshold, Scalar(host, "SELECT growth_capsule_exp FROM accounts;"));

        await first.SendAsync(3, [], ct);
        await first.ReadUntilAsync(frame => frame.Is(1, 3), ct);
        var (relogMember, relogTicket) = await host.IssueTicketAsync("growth-capsule", ct);
        using var second = await host.ConnectAsync("growth capsule relog", ct);
        await second.LoginAsync(relogMember, relogTicket, ct);
        await second.SelectCharacterAsync(ct);
        Assert.DoesNotContain(second.Frames, frame => frame.Is(0, 0x0025));
        await AssertTownEntryGaugeAsync(second, Threshold, scale.ExperienceForLevel(86), ct);
        Assert.Equal(new ushort[] { Claim, 0x000E, 0x0025 }, await ClaimAsync(second, ct));
        Assert.Equal(2, CapsuleCount(host, "CapsuleOne"));
        Assert.Equal(packedCount, CapsuleCount(host, "CapsuleTwo"));
        Assert.Equal(0, Scalar(host, "SELECT growth_capsule_exp FROM accounts;"));

        await second.SendAsync(0x0007, [], ct);
        await second.FenceAsync(ct);
        await host.ExecuteSqlAsync($"UPDATE accounts SET growth_capsule_exp={Threshold};", ct);
        var beforeSelect = second.Frames.Count();
        await second.SelectCharacterAsync(ct, rosterIndex: 2);
        Assert.Equal(Scalar(host, "SELECT character_id FROM characters WHERE name='CapsuleBelow';"), second.WireUserId);
        await ReportTownPositionAsync(second, ct);
        Assert.DoesNotContain(second.Frames.Skip(beforeSelect), frame => frame.Is(0, 0x0025));
        Assert.Equal(new ushort[] { Claim, 0x0025 }, await ClaimAsync(second, ct));
        Assert.Equal(new byte[] { 0, 0 }, second.Frames.Last(frame => frame.Is(1, Claim)).Body.ToArray());
        Assert.Equal(0u, Gauge(second.Frames.Last(frame => frame.Is(0, 0x0025))));
        Assert.Equal(0, CapsuleCount(host, "CapsuleBelow"));
        Assert.Equal(Threshold, Scalar(host, "SELECT growth_capsule_exp FROM accounts;"));
    }

    private static async Task AssertTownEntryGaugeAsync(WireClient player, uint gauge, uint experience, CancellationToken ct)
    {
        var seen = player.Frames.Count();
        await ReportTownPositionAsync(player, ct);
        var update = player.Frames.Skip(seen).Where(frame => frame.Is(0, 0x0016) || frame.Is(0, 0x0025)).ToArray();
        Assert.Equal(new ushort[] { 0x0016, 0x0025 }, update.Select(frame => frame.Type));
        Assert.Equal(gauge, Gauge(update[1]));
        Assert.Equal(experience, BinaryPrimitives.ReadUInt32LittleEndian(update[1].Body[1..]));
    }

    private static async Task ReportTownPositionAsync(WireClient player, CancellationToken ct)
    {
        // The first A21 report carries the spawn position even if the character has not started walking.
        var position = player.Frames.Last(frame => frame.Is(0, 0x0016));
        await player.SendAsync(0x0023, position.Body[2..].ToArray(), ct);
        await player.FenceAsync(ct);
    }

    private static async Task FillRewardSlotsAsync(CharacterizationHost host, CancellationToken ct)
    {
        var placement = await host.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(Capsule, ct);
        Assert.NotNull(placement);
        var character = new CharacterId(checked((int)Scalar(host, "SELECT character_id FROM characters WHERE name='CapsuleTwo';")));
        var capacities = host.Services.GetRequiredService<IInventoryCapacityDomainService>();
        var band = placement.Destination;
        var open = await capacities.OpenSlotCountAsync(ContainerId.ForCharacter(character, InventoryContainerType.Main), band.Space, ct);
        var slots = Enumerable.Range(0, 6).Select(i => new BusinessSlot(BusinessInventorySpace.QuickSlot, i))
            .Concat(Enumerable.Range(band.FirstIndex, Math.Min(band.LastIndex + 1, open) - band.FirstIndex)
                .Select(i => new BusinessSlot(band.Space, i)));
        var count = placement.StackLimit > 0 ? placement.StackLimit : int.MaxValue;
        var countBytes = Convert.ToHexString(BitConverter.GetBytes(count));
        var itemBytes = Convert.ToHexString(BitConverter.GetBytes(Capsule));
        var sql = slots.Select(LegacyInventoryStorageCoordinates.ToStorage).Select(slot => $"""
            INSERT INTO items(item_core)
            SELECT CAST(substr(i.item_core,1,5) || X'{countBytes}' || substr(i.item_core,10) AS BLOB)
            FROM items i JOIN item_slots s ON s.core_uid=i.item_uid
            JOIN characters c ON c.character_id=s.owner_id
            WHERE c.name='CapsuleOne' AND s.owner_scope='character'
            AND substr(hex(i.item_core),3,8)='{itemBytes}'
            LIMIT 1;
            INSERT OR IGNORE INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
            SELECT 'character',character_id,0,{slot.Index},'template',{Capsule},last_insert_rowid(),{count}
            FROM characters WHERE name='CapsuleTwo';
            """);
        await host.ExecuteSqlAsync(string.Join(Environment.NewLine, sql), ct);
    }

    private static async Task<ushort[]> ClaimAsync(WireClient player, CancellationToken ct, byte[]? body = null)
    {
        var seen = player.Frames.Count();
        await player.SendAsync(Claim, body ?? [], ct);
        await player.FenceAsync(ct);
        return player.Frames.Skip(seen).Where(frame => frame.Is(1, Claim) || frame.Is(0, 0x000E) || frame.Is(0, 0x0025))
            .Select(frame => frame.Type).ToArray();
    }

    private static uint Gauge(WireFrame frame)
    {
        Assert.Equal(83, frame.Body.Length);
        return BinaryPrimitives.ReadUInt32LittleEndian(frame.Body[0x37..]);
    }

    private static long CapsuleCount(CharacterizationHost host, string name) =>
        Scalar(host, "SELECT COALESCE(SUM(s.count),0) FROM item_slots s JOIN items i ON s.core_uid=i.item_uid " +
            $"JOIN characters c ON c.character_id=s.owner_id WHERE s.owner_scope='character' AND s.list_type=0 AND c.name='{name}' " +
            $"AND substr(hex(i.item_core),3,8)='{Convert.ToHexString(BitConverter.GetBytes(Capsule))}';");

    private static long Scalar(CharacterizationHost host, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={host.DatabasePath};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }
}
