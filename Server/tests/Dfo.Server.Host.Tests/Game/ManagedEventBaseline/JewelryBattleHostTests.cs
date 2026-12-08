using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.OnlineTicketRefill;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class JewelryBattleHostTests
{
    private const int EventId = 2380;
    private const ushort Start = 0x04F2;
    private const ushort Check = 0x04F3;
    private const ushort Progress = 0x049D;
    private const ushort Result = 0x04BF;
    private const int Ticket = 490003590;
    private const int Coin = 490003582;
    private const int Fragment = JewelryBattleView.FragmentItemId;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Jewelry_battle_is_off_initially_and_uses_the_managed_calendar()
    {
        await using var server = await StartServerAsync();
        var initial = Assert.Single((await server.ListAsGmAsync()).Entries, item => item.EventId == EventId);
        Assert.False(initial.Enabled);

        await OpenAsync(server);
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        var calendar = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
        Assert.Single(calendar.Information, item => item.EventId == EventId);
        AssertProgress(server.SelectedFrames, completed: 0, today: 0);
        Assert.Equal(1, await server.PendingJewelryMailAsync(Ticket));

        using (var disabled = await server.ChangeAsGmAsync(new EventChange(EventId, 2, "disable")))
            Assert.True(disabled.IsSuccessStatusCode, await disabled.Content.ReadAsStringAsync());
        using (var season = await server.ChangeAsGmAsync(new EventChange(EventId, 3,
            "new-season", "Jewelry Battle", "Jewelry", "", "", "", server.Now.AddHours(-1), server.Now.AddDays(2))))
            Assert.True(season.IsSuccessStatusCode, await season.Content.ReadAsStringAsync());
        using (var enabled = await server.ChangeAsGmAsync(new EventChange(EventId, 4, "enable")))
            Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
        await server.GrantJewelryDailyTicketAsync();
        Assert.Equal(1, await server.PendingJewelryMailAsync(Ticket));
    }

    [PvfFact]
    [Trait("Category", "Integration")]
    public async Task Recommended_monsters_drop_fragments_and_the_native_action_spends_exactly_five()
    {
        var archive = new PvfContentOptions().ResolveArchivePath()!;
        await using var server = await StartServerAsync(pvfArchive: archive, fragmentDropPercent: 100);
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.Empty(await server.JewelryFragmentDropsAsync(104));
        await OpenAsync(server);
        Assert.Empty(await server.JewelryFragmentDropsAsync(1));
        Assert.Empty(await server.JewelryFragmentDropsAsync(104, canDrop: false));
        Assert.Equal(2, (await server.JewelryFragmentDropsAsync(104)).Length);

        await server.GrantJewelryTestTicketsAsync(Fragment, 4);
        var slot = await server.BeanstalkItemSlotAsync(Fragment, 4);
        var use = new byte[19];
        BinaryPrimitives.WriteUInt16LittleEndian(use, slot);
        BinaryPrimitives.WriteUInt32LittleEndian(use.AsSpan(7), 0x83);
        Assert.Equal(0, Body(await server.SendJewelryWireAsync(0x0204, use), 1, 0x0204)[0]);
        Assert.Equal(4, await server.CarriedJewelryCountAsync(Fragment));
        Assert.Equal(0, await server.CarriedJewelryCountAsync(Ticket));

        await server.GrantJewelryTestTicketsAsync(Fragment, 7);
        Assert.Equal(1, Body(await server.SendJewelryWireAsync(0x0204, use), 1, 0x0204)[0]);
        Assert.Equal(6, await server.CarriedJewelryCountAsync(Fragment));
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Ticket));
        await server.SendJewelryWireAsync(0x0204, use, fresh: false, replayPrevious: true);
        Assert.Equal(6, await server.CarriedJewelryCountAsync(Fragment));
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Ticket));
        Assert.Equal(new byte[] { 1 }, Body(await server.SendJewelryWireAsync(Start, StartBody(0)), 1, Start));
        Assert.Equal(0, await server.CarriedJewelryCountAsync(Ticket));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task An_unreadable_item_archive_leaves_the_event_unavailable_without_breaking_management()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
            services.AddSingleton<IItemPlacementDefinitionSource, UnavailableJewelryContent>());
        var activity = Assert.Single((await server.ListAsGmAsync()).Entries, item => item.EventId == EventId);
        Assert.False(activity.Available);
        Assert.False(activity.Enabled);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Native_requests_use_a_ticket_settle_once_and_enforce_the_account_day_limit()
    {
        var place = new TestPlace();
        await using var server = await StartServerAsync(place);
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(0)), 1, Start));
        Assert.Equal(0, await server.PendingJewelryMailAsync(Ticket));

        await OpenAsync(server);
        await server.GrantJewelryDailyTicketAsync();
        await server.GrantJewelryDailyTicketAsync();
        Assert.Equal(1, await server.PendingJewelryMailAsync(Ticket));
        Assert.Equal(new byte[] { 0, 0x11 }, Body(await server.SendJewelryWireAsync(Start, StartBody(0)), 1, Start));
        await server.ClaimJewelryMailAsync(Ticket);
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Ticket));

        place.Place = ItemUsePlace.Village;
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(0)), 1, Start));
        place.Place = ItemUsePlace.SeriaRoom;
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(3)), 1, Start));
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(2), fresh: false), 1, Start));
        var first = await server.SendJewelryWireAsync(Start, StartBody(2));
        Assert.Equal(new byte[] { 1 }, Body(first, 1, Start));
        Assert.Contains(first, frame => Is(frame, 0, 0x000E));
        AssertProgress(first, completed: 0, today: 1);
        Assert.Equal(0, await server.CarriedJewelryCountAsync(Ticket));
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(2)), 1, Start));

        server.Now += TimeSpan.FromSeconds(15);
        Assert.Empty(await server.SendJewelryWireAsync(Check, CheckBody(1, 16, 60), fresh: false));
        Assert.Empty(await server.SendJewelryWireAsync(Check, CheckBody(0, 16, 16)));
        using (var disabled = await server.ChangeAsGmAsync(new EventChange(EventId, 2, "disable")))
            Assert.True(disabled.IsSuccessStatusCode, await disabled.Content.ReadAsStringAsync());
        Assert.Equal(new byte[] { 0, 0x13 }, Body(await server.SendJewelryWireAsync(Start, StartBody(2)), 1, Start));
        var completed = await server.SendJewelryWireAsync(Check, CheckBody(1, 16, 60));
        AssertResult(completed, score: 60, coins: 3);
        AssertProgress(completed, completed: 1, today: 1);
        Assert.Empty(await server.SendJewelryWireAsync(Check, CheckBody(1, 16, 60)));
        Assert.Equal(3, await server.PendingJewelryMailAsync(Coin));
        using (var reopened = await server.ChangeAsGmAsync(new EventChange(EventId, 3, "enable")))
            Assert.True(reopened.IsSuccessStatusCode, await reopened.Content.ReadAsStringAsync());

        await server.GrantJewelryTestTicketsAsync(Ticket, 5);
        for (var used = 2; used <= 5; used++)
        {
            Assert.Equal(new byte[] { 1 }, Body(await server.SendJewelryWireAsync(Start, StartBody(1)), 1, Start));
            server.Now += TimeSpan.FromSeconds(used == 5 ? 95 : 3);
            var zeroScore = await server.SendJewelryWireAsync(Check, CheckBody(1, 0, 0));
            AssertResult(zeroScore, score: 0, coins: 0);
            AssertProgress(zeroScore, completed: used, today: used);
        }
        Assert.Equal(1, await server.PendingJewelryMailAsync(490003583));
        Assert.Equal(3, await server.PendingJewelryMailAsync(Coin));
        var limit = await server.SendJewelryWireAsync(Start, StartBody(0));
        Assert.Equal(new byte[] { 0, 0x12 }, Body(limit, 1, Start));
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Ticket));

        server.Now += TimeSpan.FromDays(1);
        await server.GrantJewelryDailyTicketAsync();
        Assert.Equal(1, await server.PendingJewelryMailAsync(Ticket));
        AssertProgress(await server.SendJewelryWireAsync(Start, StartBody(0)), completed: 5, today: 1);
        AssertProgress(await server.SendJewelryWireAsync(Check, CheckBody(1, 1000, 1000)), completed: 5, today: 1, reset: true);
        Assert.Empty(await server.SendJewelryWireAsync(Check, CheckBody(1, 0, 0)));
        await server.ClaimJewelryMailAsync(Ticket);
        AssertProgress(await server.SendJewelryWireAsync(Start, StartBody(1)), completed: 5, today: 2);
        server.Now += TimeSpan.FromSeconds(101);
        AssertProgress(await server.SendJewelryWireAsync(Check, CheckBody(1, 60, 60)), completed: 5, today: 2, reset: true);
        Assert.Equal(3, await server.PendingJewelryMailAsync(Coin));
    }

    [PvfFact]
    [Trait("Category", "Integration")]
    public async Task Real_pvf_allows_the_seria_room_ticket_and_cashys_coin_exchange()
    {
        var archive = new PvfContentOptions().ResolveArchivePath()!;
        const int product = 490003581;
        await using var server = await StartServerAsync(pvfArchive: archive, enableTownNpc: true);
        await OpenAsync(server);
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        await server.ClaimJewelryMailAsync(Ticket);
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Ticket));
        Assert.Equal(new byte[] { 1 }, Body(await server.SendJewelryWireAsync(Start, StartBody(0)), 1, Start));
        server.Now += TimeSpan.FromSeconds(5);
        AssertResult(await server.SendJewelryWireAsync(Check, CheckBody(1, 1, 1)), score: 1, coins: 1);
        await server.ClaimJewelryMailAsync(Coin);
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Coin));

        var buy = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(buy, product);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(8), 101217);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(12), 20208);
        using (var disabled = await server.ChangeAsGmAsync(new EventChange(EventId, 2, "disable")))
            Assert.True(disabled.IsSuccessStatusCode, await disabled.Content.ReadAsStringAsync());
        Assert.Equal(0, Body(await server.SendJewelryWireAsync(0x0015, buy), 1, 0x0015)[0]);
        Assert.Equal(1, await server.CarriedJewelryCountAsync(Coin));
        using (var enabled = await server.ChangeAsGmAsync(new EventChange(EventId, 3, "enable")))
            Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
        Assert.Equal(1, Body(await server.SendJewelryWireAsync(0x0015, buy), 1, 0x0015)[0]);
        Assert.Equal(0, await server.CarriedJewelryCountAsync(Coin));
        Assert.Equal(1, await server.CarriedJewelryCountAsync(product));
    }

    [JewelryPvfFact]
    [Trait("Category", "Integration")]
    public async Task Dynamic_cashy_is_removed_and_replaced_in_the_private_gate_and_never_duplicated_on_static_content()
    {
        await using var server = await StartServerAsync(pvfArchive: JewelryPvfFactAttribute.Archive, enableTownNpc: true);
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        server.StandInDarkCitySeriaRoom();
        Assert.Equal(new[] { false }, Actions(await server.JewelryRoomArrivalAsync()));

        await OpenAsync(server);
        Assert.Equal(2, await server.DrainConfigurationRefreshAsync());
        Assert.Equal(new[] { false, true }, Actions(server.SelectedMessages).TakeLast(2));
        Assert.Equal(new[] { false, true }, Actions(await server.JewelryRoomArrivalAsync()));
        Assert.Contains(server.SelectedMessages.OfType<EventInformationMessage>().Last().Information, x => x.EventId == EventId);

        using (var disabled = await server.ChangeAsGmAsync(new EventChange(EventId, 2, "disable")))
            Assert.True(disabled.IsSuccessStatusCode, await disabled.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        Assert.Equal(new[] { false }, Actions(server.SelectedMessages));
        Assert.DoesNotContain(server.SelectedMessages.OfType<EventInformationMessage>().Single().Information, x => x.EventId == EventId);

        var original = new PvfContentOptions().ResolveArchivePath();
        Assert.NotNull(original);
        await using var baseline = await StartServerAsync(pvfArchive: original, enableTownNpc: true);
        await OpenAsync(baseline);
        await baseline.SeedPlayerAsync();
        await baseline.SelectCharacterAsync();
        baseline.StandInDarkCitySeriaRoom();
        Assert.Empty(Actions(await baseline.JewelryRoomArrivalAsync()));

        static IEnumerable<bool> Actions(IEnumerable<IGameServerMessage> frames) =>
            frames.OfType<ActivityNpcDisplayMessage>()
                .Where(row => row.Placement.Position.NpcId == 20208).Select(row => row.Visible);
    }

    private sealed class JewelryPvfFactAttribute : FactAttribute
    {
        internal static string? Archive => Environment.GetEnvironmentVariable("JEWELRY_BATTLE_TEST_PVF");

        public JewelryPvfFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Archive) || new PvfContentOptions().ResolveArchivePath() is null)
                Skip = "Set PVF_ARCHIVE_PATH to the source PVF and JEWELRY_BATTLE_TEST_PVF to the derived Cashy test PVF.";
        }
    }

    private static Task<ManagedEventBaselineHost> StartServerAsync(TestPlace? places = null, string? pvfArchive = null,
        bool enableTownNpc = false, int fragmentDropPercent = 15) =>
        ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>();
            services.AddSessionEntryParticipant<OnlineTicketRefillEntryParticipant>();
            if (pvfArchive is null)
            {
                services.AddSingleton<IItemPlacementDefinitionSource, JewelryItemContent>();
                services.AddSingleton<ICharacterItemUseDomainService>(places ?? new TestPlace());
            }
        }, realArchive: pvfArchive, overrides: new Dictionary<string, string?>
        {
            ["JewelryBattle:EnableTownNpc"] = enableTownNpc.ToString(),
            ["JewelryBattle:FragmentDropPercent"] = fragmentDropPercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });

    private static async Task OpenAsync(ManagedEventBaselineHost server)
    {
        using var configured = await server.ChangeAsGmAsync(new EventChange(EventId, 0,
            "configure", "Jewelry Battle", "Jewelry", "", "", "", server.Now.AddHours(-1), server.Now.AddDays(2)));
        Assert.True(configured.IsSuccessStatusCode, await configured.Content.ReadAsStringAsync());
        using var enabled = await server.ChangeAsGmAsync(new EventChange(EventId, 1, "enable"));
        Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
    }

    private static byte[] StartBody(uint difficulty)
    {
        var body = new byte[18];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), difficulty);
        return body;
    }

    private static byte[] CheckBody(uint finish, uint partial, uint total)
    {
        var body = new byte[26];
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), finish);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(18), partial);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(22), total);
        return body;
    }

    private static void AssertProgress(IReadOnlyList<byte[]> frames, int completed, int today, bool reset = false)
    {
        var body = Body(frames, 0, Progress);
        Assert.Equal(37, body.Length);
        Assert.Equal(EventId, BinaryPrimitives.ReadInt32LittleEndian(body));
        Assert.Equal(0, body[4]);
        Assert.Equal(completed, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(5)));
        Assert.Equal(today, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(9)));
        Assert.Equal(reset ? 1 : 0, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(13)));
    }

    private static void AssertResult(IReadOnlyList<byte[]> frames, int score, int coins)
    {
        var body = Body(frames, 0, Result);
        Assert.Equal(12, body.Length);
        Assert.Equal(score, BinaryPrimitives.ReadInt32LittleEndian(body));
        Assert.Equal(coins, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(8)));
    }

    private static byte[] Body(IReadOnlyList<byte[]> frames, byte family, ushort type) =>
        Assert.Single(frames, frame => Is(frame, family, type))[15..];

    private static bool Is(byte[] frame, byte family, ushort type) =>
        frame[0] == family && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

    private sealed class JewelryItemContent : IItemPlacementDefinitionSource
    {
        private readonly IItemPlacementDefinitionSource fallback = new GmMailTestContent();

        public ValueTask<ItemPlacement?> GetAsync(int itemId, CancellationToken ct) => itemId switch
        {
            Ticket or Coin or Fragment => ValueTask.FromResult<ItemPlacement?>(new(11, 1000, new(BusinessInventorySpace.Material, 0, 55))),
            >= 490003583 and <= 490003588 => ValueTask.FromResult<ItemPlacement?>(new(2, 1000, new(BusinessInventorySpace.Consumable, 0, 47))),
            _ => fallback.GetAsync(itemId, ct),
        };
    }

    private sealed class TestPlace : ICharacterItemUseDomainService
    {
        public ItemUsePlace Place { get; set; } = ItemUsePlace.SeriaRoom;
        public ValueTask<ItemUsePlace?> PlaceAsync(CharacterId character, CancellationToken ct) => ValueTask.FromResult<ItemUsePlace?>(Place);
        public ValueTask<ItemUsability> CanUseAsync(CharacterId character, int itemId, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ItemUsability> CanUseAtAsync(CharacterId character, int itemId, DateTimeOffset at, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ItemUseCandidate?> FactsAsync(CharacterId character, ItemCooldownPolicy? cooldown, DateTimeOffset at, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class UnavailableJewelryContent : IItemPlacementDefinitionSource
    {
        private readonly IItemPlacementDefinitionSource fallback = new GmMailTestContent();

        public ValueTask<ItemPlacement?> GetAsync(int itemId, CancellationToken ct) =>
            itemId == Ticket ? throw new FileNotFoundException("Missing jewelry ticket in isolated PVF") : fallback.GetAsync(itemId, ct);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private ushort jewelryWireSequence;
    private long jewelryWireOrdinal = 1;

    internal Task<RolledDrop[]> JewelryFragmentDropsAsync(int dungeonId, bool canDrop = true) => WriteAsync(async () =>
    {
        var context = new MonsterDropContext(DungeonRunId.New(), dungeonId, 19, new(0, 0), 1, DungeonDifficulty.Normal,
            1, 85, 0, Session.CharacterId, [new(Session.AccountId, Session.CharacterId)],
            new(new Dictionary<DropDrawEntry, int> { [DropDrawEntry.World] = 2 }))
        { AllowsActivityMonsterDrops = canDrop };
        var drops = await Get<IMonsterDropDomainService>().GenerateGroundAsync(1, context, default);
        return drops.Where(drop => drop.ItemId == JewelryBattleView.FragmentItemId && drop.Delivery == RolledDropDelivery.Ground).ToArray();
    });

    internal async Task<IReadOnlyList<IGameServerMessage>> JewelryRoomArrivalAsync() =>
        (await Get<ManagedEventClientProjection>().ComposeAsync(
            new ManagedEventClientContext.TownAreaArrival(Session, Now, 2, 0), default))
        .At(ManagedEventClientAnchor.AfterTownAreaArrival);

    internal async Task<IReadOnlyList<byte[]>> SendJewelryWireAsync(ushort type, byte[] body, bool fresh = true,
        bool replayPrevious = false)
    {
        outbound.Clear();
        var sequence = replayPrevious ? jewelryWireSequence : ++jewelryWireSequence;
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
        {
            InboundOrdinal = ++jewelryWireOrdinal,
            SequenceIsFresh = fresh,
        };
        var binding = Services.GetServices<GameMessageDecoderRegistration>().Single(row => row.Selector == 1 && row.Type == type);
        var decoded = ((IGameMessageDecoder)Services.GetRequiredService(binding.DecoderType))
            .Decode(metadata.WithRawBody(body), body);
        if (decoded is not null)
            await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), decoded, default);
        return SelectedFrames;
    }

    internal async Task<int> PendingJewelryMailAsync(int item) =>
        int.Parse(Assert.Single(await host.ReadAsync($"SELECT COALESCE(SUM(item_count),0) FROM mailbox_attachments WHERE item_template_id={item} AND claimed_flag=0;")),
            System.Globalization.CultureInfo.InvariantCulture);

    internal async Task<int> CarriedJewelryCountAsync(int item) =>
        int.Parse(Assert.Single(await host.ReadAsync($"SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_id=1 AND owner_scope='character' AND kind='template' AND id={item};")),
            System.Globalization.CultureInfo.InvariantCulture);

    internal async Task ClaimJewelryMailAsync(int item)
    {
        var attachment = uint.Parse(Assert.Single(await host.ReadAsync(
            $"SELECT attachment_id FROM mailbox_attachments WHERE item_template_id={item} AND claimed_flag=0;")),
            System.Globalization.CultureInfo.InvariantCulture);
        await SendJewelryWireAsync(0x005F, BitConverter.GetBytes(checked(0x40000000u + attachment)));
    }

    internal async Task GrantJewelryDailyTicketAsync() =>
        _ = await WriteAsync(() => Get<Dfo.Server.Abstractions.Events.IJewelryBattleDomainService>().RefillOnlineTicketAsync(Session, default));

    internal async Task GrantJewelryTestTicketsAsync(int ticket, int count) =>
        _ = await WriteAsync(() => Get<Dfo.Server.Abstractions.Inventory.IItemGrantDomainService>().GrantAllAsync(Session.CharacterId, ticket, count, default));
}
