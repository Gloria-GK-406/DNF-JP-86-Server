using System.Buffers.Binary;
using System.Text.Json;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class MoroLaboratoryWireTests
{
    private const int VaccineTowerObjectCode = 54948;

    [PvfFact]
    public async Task Monie_is_removed_or_added_when_the_active_room_is_synchronized()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["MoroLaboratory:EnableTownNpc"] = "true" },
        }, ct);
        await OpenActivityAsync(server, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        var revision = 1L;
        Task SetAsync(string action) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            async () =>
            {
                var result = await manager.ChangeAsync(new(4130, revision, action), "npc-wire-test", DateTimeOffset.UtcNow, ct);
                revision = result.Entries.Single(entry => entry.EventId == 4130).Revision;
                await events.EnqueueAsync(new ManagedEventConfigurationChanged(4130, revision), ct);
                return result;
            }));
        await SetAsync("disable");
        using var player = await server.EnterWorldAsync("lab-npc", "lab-npc", "LabNpc", ct,
            () => PrepareCharactersAsync(server, ct));
        await MoveToGateAsync(player, ct);
        var room = new byte[16];
        room[0] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(room.AsSpan(2), 450);
        BinaryPrimitives.WriteInt16LittleEndian(room.AsSpan(4), 230);
        await player.SendAsync(0x0024, room, ct);
        await player.ReadUntilAsync(f => f.Is(0, 0x027F), ct);
        AssertMonie(player.Frames.Last(), 2);

        foreach (var action in new[] { "enable", "disable", "enable" })
        {
            await SetAsync(action);
            AssertMonie(await player.ReadUntilAsync(f => f.Is(0, 0x027F), ct), 2);
            if (action == "enable")
                AssertMonie(await player.ReadUntilAsync(f => f.Is(0, 0x027F), ct), 1);
        }
        var beforeLeaving = player.Frames.Count();
        await MoveToGateAsync(player, ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeLeaving), frame => frame.Is(0, 0x027F));
        await OpenDungeonListAsync(player, player, ct);
        await EnterDungeonAsync(player, player, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
    }

    private static void AssertMonie(WireFrame frame, byte operation)
    {
        Assert.Equal(operation, frame.Body[0]);
        Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
        Assert.Equal("[map]2 0[/map][npc]20180 `left` 610 285 0[/npc]", Encoding.ASCII.GetString(frame.Body[5..]));
    }

    [PvfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Laboratory_gate_spawn_requires_an_opt_in(bool optedIn)
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["MoroLaboratory:TestEntranceCharacterId"] = optedIn ? "1" : null },
        }, ct);
        await OpenActivityAsync(server, ct);
        using var player = await server.EnterWorldAsync("lab-entrance", "lab-entrance", "LabEntrance", ct,
            () => PrepareCharactersAsync(server, ct));
        var positions = server.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        var position = positions.PositionOf(new CharacterId(player.WireUserId));
        Assert.NotNull(position);
        Assert.Equal(optedIn, position is { TownId: 2, AreaId: 68 });
        if (!optedIn) return;
        Assert.Contains(player.Frames, frame => frame.Is(0, 0x0017) && frame.Body.Length >= 4
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == player.WireUserId
            && frame.Body[2] == 2 && frame.Body[3] == 68);
        await OpenDungeonListAsync(player, player, ct);
        await EnterDungeonAsync(player, player, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
    }

    [PvfFact]
    public async Task Four_rooms_lead_to_timed_defense_and_only_a_success_sends_one_reward()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?>
            {
                ["MoroLaboratory:DefenseSeconds"] = "4",
                ["MoroLaboratory:RewardFragments"] = "2",
            },
        }, ct);
        var runs = server.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        using var player = await server.EnterWorldAsync("laboratory", "lab-player", "LabPlayer", ct,
            () => PrepareCharactersAsync(server, ct));
        var character = new CharacterId(player.WireUserId);
        await MoveToGateAsync(player, ct);
        await OpenDungeonListAsync(player, player, ct);
        await SelectAsync(player, ct);
        Assert.Null(runs.Find(character));
        Assert.Contains(player.Frames, frame => frame.Is(1, 0x0010) && frame.Body[0] == 0);
        Assert.Equal(0L, await CountAsync(server, "SELECT COUNT(*) FROM character_daily_counters WHERE counter_key LIKE 'moro-laboratory.%'", ct));

        await OpenActivityAsync(server, ct);

        await EnterDungeonAsync(player, player, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
        await ReachDefenseAsync(player, runs, character, ct);
        var boss = Assert.IsType<DungeonRunState>(runs.Find(character)).CurrentCellState.Actors.Single(actor => actor.Actor.IsBoss);
        await player.SendAsync(0x0027, DeathBody(boss.Sequence, player.WireUserId), ct);
        await player.FenceAsync(ct);
        Assert.False(runs.Find(character)!.ClearOpen);
        Assert.Equal(0L, await RewardCountAsync(server, ct));
        await player.ReadUntilAsync(frame => frame.Is(0, 0x001F), ct);
        Assert.True(runs.Find(character)!.ClearOpen);
        Assert.Contains(player.Frames, frame => frame.Is(0, 0x0227) && frame.Body.SequenceEqual(new byte[] { 0x22, 0x10, 0, 0, 2 }));
        var beforeResult = player.Frames.Count();
        await player.SendAsync(0x002E, new byte[53], ct);
        await player.FenceAsync(ct);
        Assert.Contains(player.Frames.Skip(beforeResult), frame => frame.Is(0, 0x0022));
        await player.SendAsync(0x002E, new byte[53], ct);
        await player.SendAsync(0x0027, DeathBody(VaccineTowerObjectCode, player.WireUserId, passive: true), ct);
        await player.FenceAsync(ct);
        await player.SendAsync(0x0045, [], ct);
        await player.ReadUntilAsync(frame => frame.Is(1, 0x0046), ct);
        var carriedGold = await CountAsync(server, "SELECT carried_gold FROM character_stats WHERE character_id=1", ct);
        await player.SendAsync(0x0047, [1, 0], ct);
        await player.ReadUntilAsync(frame => frame.Is(1, 0x0047), ct);
        var cards = Assert.IsType<ClearRewardCardSet>(runs.Find(character)!.ClearRewardCards);
        Assert.True(cards.IsClaimed(ClearRewardCardKind.Free, 0));
        Assert.Empty(cards.Paid.Slots);
        Assert.Null(cards.BlackDiamond);
        Assert.Equal(4, cards.Free.Slots.Count);
        Assert.All(cards.Free.Slots, slot => Assert.Null(slot.Item));
        Assert.Equal(0, cards.Free.Gold);
        Assert.Equal(carriedGold, await CountAsync(server, "SELECT carried_gold FROM character_stats WHERE character_id=1", ct));
        Assert.Equal(1L, await RewardCountAsync(server, ct));
        await BackToGateAsync(player, ct);

        await EnterDungeonAsync(player, player, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
        await ReachDefenseAsync(player, runs, character, ct);
        var destroyed = DeathBody(VaccineTowerObjectCode, player.WireUserId, passive: true);
        var beforeFailure = player.Frames.Count();
        await player.SendAsync(0x0027, destroyed, ct);
        await player.SendAsync(0x0027, destroyed, ct);
        await player.FenceAsync(ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0017), ct);
        Assert.Null(runs.Find(character));
        Assert.DoesNotContain(player.Frames.Skip(beforeFailure), frame => frame.Is(0, 0x001F));
        Assert.Equal(1L, await RewardCountAsync(server, ct));
        await OpenDungeonListAsync(player, player, ct);

        await EnterDungeonAsync(player, player, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
        await BackToGateAsync(player, ct);
        await SelectAsync(player, ct);
        Assert.Null(runs.Find(character));
        Assert.Equal(0xF6, player.Frames.Last(frame => frame.Is(1, 0x0010)).Body[1]);
        Assert.Equal(3L, await CountAsync(server, "SELECT value FROM character_daily_counters WHERE counter_key LIKE 'moro-laboratory.%'", ct));
        Assert.Equal(1L, await RewardCountAsync(server, ct));
        var entry = server.Services.GetRequiredService<IMoroLaboratoryEntryDomainService>();
        var at = DateTimeOffset.UtcNow;
        var (today, followingDay) = await TestGameplay.RunAsync(server.Services, () => TestUseCase.ReadAsync(server.Services,
            async () => (await entry.ReadRemainingEntriesAtAsync(character, at, ct),
                await entry.ReadRemainingEntriesAtAsync(character, at.AddDays(1), ct))));
        Assert.Equal((byte)0, today);
        Assert.Equal((byte)3, followingDay);
    }

    [PvfFact]
    public async Task Party_members_each_pay_one_entry_and_receive_one_attachment()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["MoroLaboratory:DefenseSeconds"] = "4" },
        }, ct);
        await OpenActivityAsync(server, ct);
        var (owner, peer) = await TwoPlayersInTownAsync(server, ct, () => PrepareCharactersAsync(server, ct));
        using var leader = owner;
        using var member = peer;
        Assert.All(new[] { leader, member }, player => Assert.Contains(player.Frames, frame => frame.Is(0, 0x033F)
            && frame.Body.SequenceEqual(Convert.FromHexString("00000000010000002210000000000000"))));
        await FormPartyAsync(leader, member, ct);
        await MoveToGateAsync(leader, ct);
        await OpenDungeonListAsync(leader, member, ct);
        await SelectAsync(leader, ct);
        Assert.Equal(0x13, leader.Frames.Last(frame => frame.Is(1, 0x0010)).Body[1]);
        Assert.Equal(0L, await CountAsync(server, "SELECT COUNT(*) FROM character_daily_counters WHERE counter_key LIKE 'moro-laboratory.%'", ct));
        await leader.SendAsync(0x0084, [], ct);
        await FenceAllAsync(ct, leader, member);
        await MoveToGateAsync(member, ct);
        await OpenDungeonListAsync(leader, member, ct);
        await EnterDungeonAsync(leader, member, MoroLaboratory.DungeonId, frame => frame.Is(0, 0x001D), ct);
        var runs = server.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        var character = new CharacterId(leader.WireUserId);
        await ReachDefenseAsync(leader, runs, character, ct, member);
        await leader.ReadUntilAsync(frame => frame.Is(0, 0x001F), ct);
        await member.ReadUntilAsync(frame => frame.Is(0, 0x001F), ct);
        await leader.SendAsync(0x002E, new byte[53], ct);
        await member.SendAsync(0x002E, new byte[53], ct);
        await leader.SendAsync(0x0045, [], ct);
        await member.SendAsync(0x0045, [], ct);
        await leader.ReadUntilAsync(frame => frame.Is(1, 0x0046), ct);
        await member.ReadUntilAsync(frame => frame.Is(1, 0x0046), ct);
        await leader.SendAsync(0x0047, [0, 0], ct);
        await leader.ReadUntilAsync(frame => frame.Is(1, 0x0047), ct);
        await member.ReadUntilAsync(frame => frame.Is(1, 0x0047), ct);
        Assert.Equal(2L, await CountAsync(server, "SELECT COUNT(*) FROM character_daily_counters WHERE counter_key LIKE 'moro-laboratory.%' AND value=1", ct));
        Assert.Equal(2L, await CountAsync(server, """
            SELECT COUNT(DISTINCT mail.receiver_character_id) FROM mailbox_attachments attachment
            JOIN mailbox_messages mail ON mail.message_id=attachment.message_id
            WHERE attachment.item_template_id=490002385 AND attachment.item_count=4
            """, ct));
        Assert.Equal(2L, await CountAsync(server, "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=490002385", ct));
    }

    private static async Task ReachDefenseAsync(WireClient player, IDungeonRunQueryDomainService runs, CharacterId character,
        CancellationToken ct, WireClient? member = null)
    {
        foreach (var (map, next) in new[] { (25640, new MazeCell(1, 0)), (25641, new MazeCell(2, 0)), (25642, new MazeCell(2, 1)) })
        {
            await LoadAsync(player, ct);
            if (member is not null) await LoadAsync(member, ct);
            var run = Assert.IsType<DungeonRunState>(runs.Find(character));
            Assert.Equal(map, run.CurrentRoomMapId);
            Assert.False(run.Layout.ConsumesFatigue);
            foreach (var actor in run.CurrentCellState.Actors.Where(actor => actor.BlocksClear && !actor.IsDead))
                await player.SendAsync(0x0027, DeathBody(actor.Sequence, player.WireUserId), ct);
            await player.FenceAsync(ct);
            await player.SendAsync(0x002D, [next.X, next.Y, 0, 0, 0, 0, 0, 0, 0, 0], ct);
            await player.FenceAsync(ct);
        }

        Assert.Equal(25643, runs.Find(character)!.CurrentRoomMapId);
        Assert.Null(runs.Find(character)!.ModeState);
        await LoadAsync(player, ct);
        if (member is not null) await LoadAsync(member, ct);
        var state = Assert.IsType<DungeonRunModeState.MoroLaboratory>(runs.Find(character)!.ModeState);
        await LoadAsync(player, ct);
        Assert.Equal(state, runs.Find(character)!.ModeState);
    }

    private static Task PrepareCharactersAsync(CharacterizationHost server, CancellationToken ct) =>
        server.ExecuteSqlAsync("UPDATE characters SET level=30, exp=50000000, tutorial_completed=1", ct);

    private static async Task OpenActivityAsync(CharacterizationHost server, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var open = new EventConfiguration(1, "permanent", true, "Laboratory", "Lab", "", "", "", now.AddDays(-1), now.AddDays(1));
        var configuration = JsonSerializer.Serialize(open).Replace("'", "''", StringComparison.Ordinal);
        await server.ExecuteSqlAsync($"INSERT INTO event_configuration(event_id,revision,input) VALUES(4130,1,'{configuration}')", ct);
    }

    private static async Task MoveToGateAsync(WireClient player, CancellationToken ct)
    {
        var area = new byte[16];
        area[0] = 102;
        BinaryPrimitives.WriteInt16LittleEndian(area.AsSpan(2), 1150);
        BinaryPrimitives.WriteInt16LittleEndian(area.AsSpan(4), 204);
        await player.SendAsync(0x0024, area, ct);
        await player.FenceAsync(ct);
    }

    private static async Task SelectAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x0010, [.. U32(MoroLaboratory.DungeonId), 0, 0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0], ct);
        await player.FenceAsync(ct);
    }

    private static async Task BackToGateAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x002A, [], ct);
        await player.FenceAsync(ct);
        await OpenDungeonListAsync(player, player, ct);
    }

    private static async Task LoadAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x0025, new byte[8], ct);
        await player.FenceAsync(ct);
    }

    private static byte[] DeathBody(int code, ushort reporter, bool passive = false)
    {
        var body = new byte[62];
        BinaryPrimitives.WriteInt32LittleEndian(body, code);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), reporter);
        body[29] = passive ? (byte)1 : (byte)0;
        return body;
    }

    private static Task<long> RewardCountAsync(CharacterizationHost server, CancellationToken ct) =>
        CountAsync(server, "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=490002385 AND item_count=2", ct);

    private static async Task<long> CountAsync(CharacterizationHost server, string sql, CancellationToken ct)
    {
        await using var db = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
        await db.OpenAsync(ct);
        await using var command = db.CreateCommand();
        command.CommandText = sql;
        return Assert.IsType<long>(await command.ExecuteScalarAsync(ct));
    }
}
