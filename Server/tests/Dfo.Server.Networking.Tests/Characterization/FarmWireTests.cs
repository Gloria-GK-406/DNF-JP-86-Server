using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class FarmWireTests
{
    [PvfTheory]
    [InlineData(2, 0, false)]
    [InlineData(14, 3, false)]
    [InlineData(22, 0, false)]
    [InlineData(22, 0, true)]
    public async Task Seria_room_guide_tracks_open_state_on_entry_and_refresh(int town, int area, bool openOnEntry)
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Settings = new Dictionary<string, string?> { ["SheepFarm:EnableTownNpc"] = "true" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var facts = server.Services.GetRequiredService<IEventService>();
        var when = CharacterizationHost.Now;
        const int id = 9508;
        await ChangeAsync(new(id, 0, "configure", "Farm", "Farm", "", "", "", when.AddDays(-1), when.AddDays(1)));
        if (openOnEntry)
            await ChangeAsync(new(id, 1, "enable"));
        var towns = server.Services.GetRequiredService<ITownDefinitionSource>();
        var room = (await towns.GetAsync(town, ct))?.AreaAt(area);
        Assert.NotNull(room);
        var hasNativeGuide = (await towns.GetNpcIdsAsync(room.MapPath, ct)).Contains(3038);
        var exp = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("farm-guide", "farm-guide", "FarmGuide", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={exp}, tutorial_completed=1, last_inn_town_id={town}", ct));
        byte[] entryOps = hasNativeGuide ? [] : openOnEntry ? [2, 1] : [2];
        Assert.Equal(entryOps, GuideOps(player.Frames));
        if (!openOnEntry)
            await RefreshAsync(new(id, 1, "enable"), [2, 1]);
        await RefreshAsync(new(id, 2, "disable"), [2]);

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change, "farm-npc-wire", when, ct);
                await facts.EnqueueAsync(new ManagedEventConfigurationChanged(id,
                    result.Entries.Single(entry => entry.EventId == id).Revision), ct);
                return result;
            }));

        async Task RefreshAsync(EventChange change, byte[] expected)
        {
            var before = player.Frames.Count();
            await ChangeAsync(change);
            await player.ReadUntilAsync(frame => hasNativeGuide ? frame.Is(0, 0x006C) : Guide(frame) && frame.Body[0] == expected[^1], ct);
            await player.FenceAsync(ct);
            Assert.Equal(hasNativeGuide ? [] : expected, GuideOps(player.Frames.Skip(before)));
        }

        bool Guide(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
            && Encoding.ASCII.GetString(frame.Body[5..]).StartsWith($"[map]{town} {area}[/map][npc]3038 ", StringComparison.Ordinal);
        byte[] GuideOps(IEnumerable<WireFrame> frames) => frames.Where(Guide).Select(frame => frame.Body[0]).ToArray();
    }

    [PvfTheory]
    [InlineData(null)]
    [InlineData(47)]
    public async Task Farm_actions_consume_real_material_persist_growth_and_grant_milestones_once(int? fixtureFeedSeconds)
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new FarmClock();
        var duration = fixtureFeedSeconds ?? 600; // Unmodified [max timegage info] in the A21 archive.
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Decorate = fixtureFeedSeconds is { } seconds
                ? services => services.AddSingleton<IFarmContentSource>(new TestFarmContent(seconds)) : null,
        }, ct);
        var exp = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("farm-player", "farm", "FarmPlayer", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={exp}, tutorial_completed=1, last_inn_town_id=2", ct));
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        const int id = 9508;
        await player.SendAsync(0x02BE, [0], ct);
        await player.FenceAsync(ct);
        Assert.Empty(await server.QueryAsync("SELECT account_id FROM event_farm_growth;", ct));
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 0, "configure", Title: "Farm", ShortName: "Farm",
                Description: "", StartNotice: "", EndNotice: "", StartsAt: clock.Now.AddDays(-1),
                EndsAt: clock.Now.AddDays(2)), "fixture", clock.Now, ct);
        }));
        // A database from the former candidate can still carry an old test override.
        await server.ExecuteSqlAsync("""
            UPDATE event_configuration SET parameters = '{"feedSeconds":5}' WHERE event_id=9508;
            """, ct);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 1, "enable"), "fixture", clock.Now, ct);
        }));
        var town = server.Services.GetRequiredService<ITownAreaDomainService>();
        var hasScene = (await server.Services.GetRequiredService<ITownDefinitionSource>().GetAsync(23, ct))?.AreaAt(0) is not null;
        if (hasScene)
        {
            await player.SendAsync(0x0024, Convert.FromHexString("17003E07FF00050100000000000000"), ct);
            await player.FenceAsync(ct);
            Assert.Equal((byte?)23, town.Find(new Dfo.Server.Data.Characters.CharacterId(1))?.Area.TownId);
        }
        var initial = await FarmAsync([0]);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(initial.AsSpan(6)));
        Assert.Equal(0, initial[8]);
        var starter = Assert.Single(await server.QueryAsync("""
            SELECT a.attachment_id,a.item_count FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'sheep-farm:%:starter' AND a.item_template_id=10005976;
            """, ct));
        Assert.Equal(24L, starter[1]);
        await FarmAsync([0]);
        Assert.Single(await server.QueryAsync("SELECT message_id FROM mailbox_messages WHERE delivery_key LIKE 'sheep-farm:%:starter';", ct));
        var claim = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(claim, checked(0x4000_0000u + (uint)(long)starter[0]!));
        await player.SendAsync(0x0060, [], ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0060), ct)).Body[0]);
        await player.SendAsync(0x005F, claim, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        var material = Assert.Single(await server.QueryAsync("SELECT slot_index,count FROM item_slots WHERE owner_scope='character' AND id=10005976;", ct));
        var slot = checked((ushort)(long)material[0]!);
        Assert.Equal(24L, material[1]);
        var create = new byte[] { 2, (byte)slot, (byte)(slot >> 8) };
        var expand = new byte[] { 1, (byte)slot, (byte)(slot >> 8) };
        var tend = new byte[] { 3, 0, 0, (byte)slot, (byte)(slot >> 8) };
        Assert.Equal(0, (await FarmAsync([2, 9, 0]))[8]);
        var expanded = await FarmAsync(expand);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(expanded.AsSpan(6)));
        Assert.Equal(20, BinaryPrimitives.ReadUInt16LittleEndian(expanded));
        Assert.Equal(4L, await CottonAsync());
        Assert.Equal(1L, await RewardCountAsync(10006003));
        await FarmAsync(expand); // insufficient payment for a second expansion
        Assert.Equal(4L, await CottonAsync());
        var planted = await FarmAsync(create);
        Assert.Equal(new byte[] { 0, 1, 0 }, planted[9..]);
        Assert.Equal(3L, await CottonAsync());
        var tended = await FarmAsync(tend);
        Assert.Equal(new byte[] { 0, 1, 1 }, tended[9..]);
        Assert.Equal(2L, await CottonAsync());
        var seq = player.LastOutboundSequence - 1;
        await player.SendAsync(0x02BE, tend, ct, replaySequence: checked((ushort)seq));
        await player.FenceAsync(ct);
        Assert.Equal(2L, await CottonAsync());
        await FarmAsync([4]);
        Assert.Equal(0L, await RewardCountAsync(10006001));
        clock.Now = clock.Now.AddSeconds(5);
        var partial = await FarmAsync([4]);
        Assert.Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(partial.AsSpan(2)));
        Assert.Equal(0L, await RewardCountAsync(10006001));
        clock.Now = clock.Now.AddSeconds(duration - 6);
        Assert.Equal((uint)(duration - 1), BinaryPrimitives.ReadUInt32LittleEndian((await FarmAsync([4])).AsSpan(2)));
        Assert.Equal(0L, await RewardCountAsync(10006001));
        clock.Now = clock.Now.AddSeconds(1);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian((await FarmAsync([4])).AsSpan(2)));
        await FarmAsync([4]);
        Assert.Equal(1L, await RewardCountAsync(10006001));
        var delivery = server.Services.GetRequiredService<IItemDeliveryDomainService>();
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => delivery.GrantByMailAsync(new(1), new(1), [new(10005976, 110)], "Farm test supply", ct)));
        var supply = Assert.Single(await server.QueryAsync("SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=10005976 AND item_count=110;", ct));
        BinaryPrimitives.WriteUInt32LittleEndian(claim, checked(0x4000_0000u + (uint)(long)supply[0]!));
        await player.SendAsync(0x0060, [], ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0060), ct)).Body[0]);
        await player.SendAsync(0x005F, claim, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        Assert.Equal(112L, await CottonAsync());
        var purchase = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(purchase, 10006002);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(8), 119);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(12), 3036);
        await player.SendAsync(0x0015, purchase, ct);
        Assert.Equal(hasScene ? 1 : 0, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0015), ct)).Body[0]);
        Assert.Equal(hasScene ? 12L : 112L, await CottonAsync());
        if (hasScene)
            Assert.Single(await server.QueryAsync("SELECT id FROM item_slots WHERE owner_scope='character' AND id=10006002;", ct));
        for (var i = 0; i < 9; i++) await FarmAsync(tend);
        Assert.Equal(new byte[] { 0, 2, 0 }, (await FarmAsync([0]))[9..]);
        await player.SendAsync(0x0024, Convert.FromHexString("02003E07FF00050100000000000000"), ct);
        await player.FenceAsync(ct);
        if (hasScene) Assert.Equal((byte?)2, town.Find(new Dfo.Server.Data.Characters.CharacterId(1))?.Area.TownId);
        var (account, ticket) = await server.IssueTicketAsync("farm", ct);
        using var next = await server.ConnectAsync("farm-next", ct);
        await next.LoginAsync(account, ticket, ct);
        await next.CreateCharacterAsync("FarmNext", ct);
        await next.SelectCharacterAsync(ct, rosterIndex: 1);
        var before = next.Frames.Count();
        await next.SendAsync(0x02BE, [0], ct);
        await next.FenceAsync(ct);
        var state = Assert.Single(next.Frames.Skip(before), frame => frame.Is(0, 0x028B));
        Assert.Equal(new byte[] { 0, 2, 0 }, state.Body[9..]);
        Assert.Equal(31, BinaryPrimitives.ReadUInt16LittleEndian(state.Body));
        Assert.Equal(1L, await RewardCountAsync(10006003));
        clock.Now = clock.Now.AddDays(3);
        var count = next.Frames.Count();
        await next.SendAsync(0x02BE, [0], ct);
        await next.FenceAsync(ct);
        Assert.DoesNotContain(next.Frames.Skip(count), frame => frame.Is(0, 0x028B));

        async Task<byte[]> FarmAsync(byte[] body)
        {
            var count = player.Frames.Count();
            await player.SendAsync(0x02BE, body, ct);
            await player.FenceAsync(ct);
            return Assert.Single(player.Frames.Skip(count), frame => frame.Is(0, 0x028B)).Body.ToArray();
        }
        async Task<long> CottonAsync() => (long)Assert.Single(await server.QueryAsync("SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND id=10005976;", ct))[0]!;
        async Task<long> RewardCountAsync(int item) => (long)Assert.Single(await server.QueryAsync($"SELECT COUNT(*) FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id) WHERE m.delivery_key LIKE 'sheep-farm:%' AND a.item_template_id={item};", ct))[0]!;
    }

    private sealed class TestFarmContent(int seconds) : IFarmContentSource
    {
        public int? FeedSeconds() => seconds;
    }

    private sealed class FarmClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
