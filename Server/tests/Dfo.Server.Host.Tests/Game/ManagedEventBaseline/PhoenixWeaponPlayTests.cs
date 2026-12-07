using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class PhoenixWeaponPlayTests
{
    [Fact]
    public async Task Native_level_rewards_are_mailed_once_per_account_and_refresh_the_claim_flags()
    {
        await using var server = await StartPlayerAsync();
        await ConfigureAsync(server, server.Now.AddDays(3));
        server.MoveIntoPrivateSeriaForPhoenix();

        Assert.Equal((0, 1u), await server.ClaimPhoenixLevelAsync(0));
        Assert.Equal((1, 1u), await server.ClaimPhoenixLevelAsync(0));
        var first = Assert.Single(await server.PhoenixMailAsync());
        var firstReward = Assert.IsType<MailAsset.Stackable>(Assert.Single(first.Attachments).Asset);
        Assert.Equal((10005152, 1), (firstReward.ItemId, firstReward.Count));

        await server.SetPhoenixRoleAsync(job: 0, level: 20);
        Assert.Equal((2, 1u), await server.ClaimPhoenixLevelAsync(1));
        Assert.Single(await server.PhoenixMailAsync());

        await server.SelectOtherPhoenixCharacterAsync();
        server.MoveIntoPrivateSeriaForPhoenix();
        Assert.Equal((1, 1u), await server.ClaimPhoenixLevelAsync(0));
        Assert.Empty(await server.PhoenixMailAsync());
        Assert.Equal((0, 3u), await server.ClaimPhoenixLevelAsync(1));
        var second = Assert.Single(await server.PhoenixMailAsync());
        var secondReward = Assert.IsType<MailAsset.Stackable>(Assert.Single(second.Attachments).Asset);
        Assert.Equal((10005153, 1), (secondReward.ItemId, secondReward.Count));

        await server.SetPhoenixRoleAsync(job: 0);
        await server.ReconnectPhoenixAsync();
        server.MoveIntoPrivateSeriaForPhoenix();
        Assert.Equal((1, 3u), await server.ClaimPhoenixLevelAsync(1));
        Assert.Single(await server.PhoenixMailAsync());
    }

    [Fact]
    public async Task Native_panel_projects_selected_character_and_progress_without_granting_items()
    {
        await using var server = await StartPlayerAsync();
        Assert.DoesNotContain(server.SelectedFrames, IsPanel);
        await ConfigureAsync(server, server.Now.AddDays(3));
        var first = ReadPanel();
        Assert.Equal(1, first[0]);
        Assert.Equal(86, BinaryPrimitives.ReadInt32LittleEndian(first.AsSpan(18)));
        Assert.NotEqual(0, first[22]);
        Assert.Equal(0, first[^1]);
        Assert.Equal(new byte[17], first[1..18]);

        await server.SeedPhoenixPanelProgressAsync();
        await server.ReconnectPhoenixAsync();
        var progress = ReadPanel();
        Assert.Equal(1, progress[0]);
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(progress.AsSpan(1)));
        Assert.Equal(9, BinaryPrimitives.ReadInt32LittleEndian(progress.AsSpan(5)));
        Assert.Equal(new byte[9], progress[9..18]);

        await server.SetPhoenixRoleAsync(job: 1);
        await server.ReconnectPhoenixAsync();
        Assert.Equal(new byte[18], ReadPanel()[..18]);

        using (var response = await server.ChangeAsGmAsync(new(PhoenixWeaponEvent.Definition.EventId, 4, "disable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        Assert.Equal(new byte[51], ReadPanel());

        byte[] ReadPanel() => Assert.Single(server.SelectedFrames, IsPanel)[15..];
        static bool IsPanel(byte[] frame) => frame[0] == 0 &&
            BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x045F;
    }

    [Fact]
    public async Task Player_receives_weapon_by_mail_and_opens_requiem_box_after_earning_it()
    {
        await using var server = await StartPlayerAsync();
        Assert.Contains("当前未开放", await server.PhoenixChatAsync("short"));
        var ends = server.Now.AddDays(3);
        await ConfigureAsync(server, ends);
        Assert.Contains("符合领取条件", await server.PhoenixChatAsync());
        Assert.Contains("请先", await server.PhoenixChatAsync("permanent"));
        Assert.Contains("限期凤凰武器已寄出", await server.PhoenixChatAsync("short"));
        Assert.Contains("已经领取", await server.PhoenixChatAsync("katana"));
        var firstMail = Assert.Single(await server.PhoenixMailAsync());
        var weaponMail = Assert.IsType<MailAsset.Equipment>(Assert.Single(firstMail.Attachments).Asset);
        await server.ClaimPhoenixMailAsync(firstMail);
        var starter = await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword);
        Assert.Equal(weaponMail.Identity, starter.Snapshot.ItemUid);
        Assert.Equal(ends.ToUnixTimeSeconds(), starter.Snapshot.Lifetime.Deadline);
        Assert.Contains("需要累计", await server.PhoenixChatAsync("permanent"));

        await server.PhoenixClearAsync(); // no weapon worn
        Assert.Contains("累计 0/3", await server.PhoenixChatAsync());
        await server.MovePhoenixWeaponAsync(wear: true);
        await server.PhoenixClearAsync(consumesFatigue: false);
        Assert.Contains("累计 0/3", await server.PhoenixChatAsync());
        for (var i = 0; i < 16; i++) await server.PhoenixClearAsync(repeat: i == 0);
        Assert.Contains("今日 15/15", await server.PhoenixChatAsync());
        Assert.Contains("可强化 5 次", await server.PhoenixChatAsync());
        server.Now = server.Now.AddDays(1);
        await server.PhoenixClearAsync();
        Assert.Contains("今日 1/15", await server.PhoenixChatAsync());
        Assert.Contains("卸到", await server.PhoenixChatAsync("permanent"));
        await server.MovePhoenixWeaponAsync(wear: false);

        Assert.Contains("强化至 +3", await server.PhoenixChatAsync("upgrade 3"));
        Assert.Contains("下一档", await server.PhoenixChatAsync("upgrade 3"));
        Assert.Contains("可强化 4 次", await server.PhoenixChatAsync());
        Assert.Contains("已永久化", await server.PhoenixChatAsync("permanent"));
        Assert.Contains("只能转换一次", await server.PhoenixChatAsync("permanent"));
        var permanent = await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword + 1);
        Assert.Equal(starter.Snapshot.ItemUid, permanent.Snapshot.ItemUid);
        Assert.Equal(starter.Snapshot.InstanceValue, permanent.Snapshot.InstanceValue);
        Assert.Equal(3, permanent.Snapshot.ReinforcementLevel);
        Assert.True(permanent.Snapshot.Lifetime.IsPermanent);
        Assert.Contains("需要 +15", await server.PhoenixChatAsync("exchange"));

        await server.ReconnectPhoenixAsync();
        Assert.Contains("可强化 4 次", await server.PhoenixChatAsync());
        for (var level = 6; level <= 15; level += 3)
            Assert.Contains($"强化至 +{level}", await server.PhoenixChatAsync($"upgrade {level}"));
        Assert.Contains("请查收邮件", await server.PhoenixChatAsync("exchange"));
        Assert.Contains("已寄送", await server.PhoenixChatAsync("exchange"));
        var reward = Assert.Single(await server.PhoenixMailAsync(), mail => mail.Attachments.Any(
            a => !a.Claimed && a.Asset is MailAsset.Stackable { ItemId: PhoenixWeaponEvent.RequiemBox, Count: 1 }));
        await server.ClaimPhoenixMailAsync(reward);
        Assert.Null(await server.FindPhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, permanent.Snapshot.ItemId));
        await server.OpenPhoenixBoxAsync();
        Assert.Equal(12, (await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, 101000027)).Snapshot.ReinforcementLevel);
        Assert.Null(await server.FindPhoenixItemAsync(BusinessInventorySpace.Consumable, PhoenixWeaponEvent.RequiemBox));
        Assert.Null(await server.FindPhoenixItemAsync(BusinessInventorySpace.QuickSlot, PhoenixWeaponEvent.RequiemBox));
        await server.ReconnectPhoenixAsync();
        Assert.Contains("已寄出", await server.PhoenixChatAsync());
        server.Now = ends;
        Assert.Contains("当前未开放", await server.PhoenixChatAsync());
    }

    [Fact]
    public async Task Program_rejects_wrong_role_and_other_character_then_expires_pending_starter_mail()
    {
        await using var server = await StartPlayerAsync();
        var ends = server.Now.AddDays(1);
        await ConfigureAsync(server, ends);
        await server.SetPhoenixRoleAsync(job: 1);
        Assert.Contains("男鬼剑士", await server.PhoenixChatAsync("katana"));
        await server.SetPhoenixRoleAsync(job: 0, level: 19);
        Assert.Contains("20 级", await server.PhoenixChatAsync("short"));
        await server.SetPhoenixRoleAsync(job: 0);
        Assert.Contains("已寄出", await server.PhoenixChatAsync("katana"));
        await server.SelectOtherPhoenixCharacterAsync();
        Assert.Contains("另一位角色", await server.PhoenixChatAsync("short"));
        Assert.Empty(await server.PhoenixMailAsync());
        await server.ReconnectPhoenixAsync();
        Assert.Single(await server.PhoenixMailAsync());
        server.Now = ends;
        Assert.Contains("当前未开放", await server.PhoenixChatAsync("permanent"));
        Assert.Empty(await server.PhoenixMailAsync());
    }

    private static async Task<ManagedEventBaselineHost> StartPlayerAsync()
    {
        var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>();
            services.AddSingleton<IGuildEconomySource, NoGuildEconomy>();
            services.AddSingleton<IEquipmentSlotDefinitionSource, PhoenixWornSlots>();
            services.AddSingleton<IItemUseRuleDefinitionSource, PhoenixItemUse>();
            services.AddSingleton<IPhoenixLevelRewardDefinitionSource, PhoenixLevelRewardFixture>();
            services.AddSingleton<ITownDefinitionSource, PhoenixTown>();
        });
        await server.SeedPlayerAsync();
        await server.SetPhoenixRoleAsync(job: 0);
        await server.SelectCharacterAsync();
        return server;
    }

    private static async Task ConfigureAsync(ManagedEventBaselineHost server, DateTimeOffset ends)
    {
        var id = PhoenixWeaponEvent.Definition.EventId;
        EventChange Configure(int threshold) => new(id, 0, "configure", "凤凰武器", "凤凰", "", "", "",
            server.Now.AddHours(-1), ends, JsonSerializer.SerializeToElement(new { permanentClears = threshold }));
        using (var response = await server.ChangeAsGmAsync(Configure(2)))
            Assert.False(response.IsSuccessStatusCode);
        using (var response = await server.ChangeAsGmAsync(Configure(3)))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        using (var response = await server.ChangeAsGmAsync(new(id, 1, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        AssertPhoenixCalendar(true);
        using (var response = await server.ChangeAsGmAsync(new(id, 2, "disable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        AssertPhoenixCalendar(false);
        using (var response = await server.ChangeAsGmAsync(new(id, 3, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        AssertPhoenixCalendar(true);

        void AssertPhoenixCalendar(bool visible)
        {
            Assert.Contains(server.SelectedFrames, frame => frame[0] == 0
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x006C);
            var calendar = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
            Assert.Equal(visible, calendar.Information.Any(entry => entry.EventId == id));
        }
    }

    private sealed class NoGuildEconomy : IGuildEconomySource
    {
        public int? ReadGoldCost() => null;
        public int? ReadDonationGoldPerPoint() => null;
        public GuildMarkPricing? ReadMarkPricing() => null;
        public GuildMedalAuraCatalog? ReadMedalAuraCatalog() => null;
        public GuildContentCatalog? ReadContentCatalog() => null;
        public GuildMonthlyContributionRule? ReadMonthlyContribution() => null;
    }

    private sealed class PhoenixTown : ITownDefinitionSource
    {
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<TownDefinition>>([]);
        public ValueTask<TownDefinition?> GetAsync(int id, CancellationToken ct) => ValueTask.FromResult<TownDefinition?>(null);
        public ValueTask<MapGeometry?> GetMapGeometryAsync(string path, CancellationToken ct) => ValueTask.FromResult<MapGeometry?>(null);
    }

    private sealed class PhoenixItemUse : IItemUseRuleDefinitionSource
    {
        public ValueTask<ItemUseRule?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<ItemUseRule?>(itemId == PhoenixWeaponEvent.RequiemBox
                ? new(true, 0, 0, 1, ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere) : null);
    }

    private sealed class PhoenixWornSlots : IEquipmentSlotDefinitionSource
    {
        public ValueTask<BusinessSlot?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<BusinessSlot?>(itemId is 401000003 or 401000004 or 401010003 or 401010004 or 101000027
                ? new(BusinessInventorySpace.WornEquipment, 0) : null);
    }

    private sealed class PhoenixLevelRewardFixture : IPhoenixLevelRewardDefinitionSource
    {
        public IReadOnlyList<PhoenixLevelReward> ReadLevels() => [new(20, 10005152), new(35, 10005153)];
    }
}

public sealed class PhoenixWeaponArchiveTests
{
    [PvfFact]
    public async Task Active_archive_resolves_all_native_phoenix_level_reward_boxes()
    {
        using var host = ProductionComposition.Build();
        var rewards = host.Provider.GetRequiredService<IPhoenixLevelRewardDefinitionSource>().ReadLevels();
        Assert.Equal([20, 35, 41, 51, 61, 66, 71], rewards.Select(reward => reward.RequiredLevel));
        Assert.Equal(Enumerable.Range(10005152, 7), rewards.Select(reward => reward.ItemId));
        var placements = host.Provider.GetRequiredService<IItemPlacementRuleService>();
        foreach (var reward in rewards)
            Assert.NotNull(await placements.PlacementForAsync(reward.ItemId, default));
    }

    [PvfFact]
    public async Task Active_archive_resolves_phoenix_weapon_pairs_and_selected_plus_twelve_reward()
    {
        using var host = ProductionComposition.Build();
        var activity = host.Provider.GetRequiredService<PhoenixWeaponEvent>();
        var availability = await activity.CheckAvailabilityAsync(PhoenixWeaponEvent.Definition.InitialConfiguration, true, default);
        Assert.Null(availability.UnavailableReason);

        var packages = host.Provider.GetRequiredService<IPackageOpeningDefinitionSource>();
        var box = await packages.GetAsync(PhoenixWeaponEvent.RequiemBox, default);
        Assert.NotNull(box);
        Assert.Equal(OpeningPackageKind.Selection, box.Kind);
        var sword = Assert.Single(Assert.Single(box.Categories, group => group.Key == new OpeningCategory(0, 0)).Rewards,
            item => item.ItemId == 101000027);
        Assert.Equal(12, sword.Upgrade);
        Assert.True((await packages.GetRewardAsync(sword.ItemId, default))?.Supported);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private ushort phoenixSequence;

    internal Task SeedPhoenixPanelProgressAsync() => WriteAsync(async () =>
    {
        var configuration = await Get<IEventPersistence>().ConfigurationAsync(PhoenixWeaponEvent.Definition.EventId, default);
        Assert.NotNull(configuration);
        var day = Get<IDailyResetRuleService>().PeriodDay(Now).DayNumber;
        await Get<IPhoenixWeaponPersistence>().SaveAsync(configuration.SeasonId, Session.AccountId,
            new(Session.CharacterId, 1, PhoenixWeaponEvent.ShortSword, 9, day, 3, 0, false, false), default);
        return true;
    });

    internal Task SetPhoenixRoleAsync(int job, int level = 86)
    {
        var experience = Get<IExperienceRuleService>().CharacterScale().ExperienceForLevel(checked((byte)level));
        return host.ExecuteAsync($"UPDATE characters SET job={job},grow_type=0,level={level},exp={experience} WHERE character_id=1;");
    }

    internal void MoveIntoPrivateSeriaForPhoenix() => TestGameplay.Run(Services, () =>
    {
        Assert.NotNull(Get<IOnlineCharacterRuntimeDomainService>().CrossInto(Session,
            new TownAreaKey(11, 2, 0), 474, 234, sharesTownPresence: false));
    });

    internal async Task ReconnectPhoenixAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        session = null;
        await SelectCharacterAsync();
    }

    internal async Task SelectOtherPhoenixCharacterAsync()
    {
        var experience = Get<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        await host.ExecuteAsync($"UPDATE characters SET name_bytes=X'4F74686572',job=0,level=86,exp={experience} WHERE character_id=47;");
        GmTestPlayers.Cleanup(host, Session);
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        session = GmTestPlayers.Publish(host, user, 1, 47, TownPort);
    }

    internal async Task<string> PhoenixChatAsync(string? action = null)
    {
        var text = Encoding.ASCII.GetBytes(action is null ? "!phoenix" : "!phoenix " + action);
        var body = new byte[11 + text.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), text.Length);
        text.CopyTo(body.AsSpan(11));
        await DispatchPhoenixFrameAsync(0x0011, body);
        var notice = Assert.Single(SelectedFrames, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x01F7);
        Assert.Equal(2, notice[15]);
        return Encoding.UTF8.GetString(notice.AsSpan(20));
    }

    internal async Task<(int Outcome, uint LevelMask)> ClaimPhoenixLevelAsync(int tier)
    {
        var body = new byte[22];
        body.AsSpan(0, 14).Fill(0xCD);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), 1);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), tier);
        await DispatchPhoenixFrameAsync(0x0477, body);

        var frames = SelectedFrames.ToArray();
        var ack = Array.FindIndex(frames, frame => frame[0] == 1
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x0477);
        var panel = Array.FindIndex(frames, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x045F);
        Assert.True(ack >= 0 && panel > ack);
        Assert.Equal(1, frames[ack][15]);
        Assert.Equal(20, frames[ack].Length);
        return (BinaryPrimitives.ReadInt32LittleEndian(frames[ack].AsSpan(16)),
            BinaryPrimitives.ReadUInt32LittleEndian(frames[panel].AsSpan(24)));
    }

    private async Task DispatchPhoenixFrameAsync(ushort type, byte[] body)
    {
        outbound.Clear();
        var registration = Get<IEnumerable<GameMessageDecoderRegistration>>().Single(item => item.Selector == 1 && item.Type == type);
        var sequence = ++phoenixSequence;
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
            { InboundOrdinal = sequence, SequenceIsFresh = true };
        var decoded = ((IGameMessageDecoder)Services.GetRequiredService(registration.DecoderType))
            .Decode(metadata.WithRawBody(body), body);
        Assert.NotNull(decoded);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), decoded, default);
    }

    internal Task<IReadOnlyList<MailView>> PhoenixMailAsync() =>
        WriteAsync(() => Get<IMailboxDomainService>().InboxAsync(Session.CharacterId, default));

    internal Task ClaimPhoenixMailAsync(MailView message)
    {
        var attachment = Assert.Single(message.Attachments);
        return DispatchPhoenixFrameAsync(0x005F, BitConverter.GetBytes(checked(0x40000000u + (uint)attachment.Id)));
    }

    internal async Task OpenPhoenixBoxAsync()
    {
        var box = await FindPhoenixItemAsync(BusinessInventorySpace.QuickSlot, PhoenixWeaponEvent.RequiemBox)
            ?? await PhoenixItemAsync(BusinessInventorySpace.Consumable, PhoenixWeaponEvent.RequiemBox);
        var game = A21InventoryLayout.ToGameSlot(box.BusinessSlot!.Value);
        var body = new byte[9]; // slot, category 0/0, selected ID, no avatar options
        BinaryPrimitives.WriteInt16LittleEndian(body, checked((short)game.Index));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 101000027);
        await DispatchPhoenixFrameAsync(0x00A0, body);
    }

    internal async Task<ItemReference> PhoenixItemAsync(BusinessInventorySpace space, int id) =>
        await FindPhoenixItemAsync(space, id) ?? throw new InvalidOperationException($"Missing expected item {id}.");

    internal Task<ItemReference?> FindPhoenixItemAsync(BusinessInventorySpace space, int id) =>
        WriteAsync(async () => (await PhoenixContainer(space).GetAllAsync(default)).SingleOrDefault(item => item.ItemId == id));

    internal Task MovePhoenixWeaponAsync(bool wear) => WriteAsync(async () =>
    {
        var from = PhoenixContainer(wear ? BusinessInventorySpace.CarriedEquipment : BusinessInventorySpace.WornEquipment);
        var to = PhoenixContainer(wear ? BusinessInventorySpace.WornEquipment : BusinessInventorySpace.CarriedEquipment);
        var item = Assert.Single(await from.GetAllAsync(default));
        var detached = await from.TakeAsync(item, null, default);
        await to.PutAsync(0, detached, default);
        await from.FlushAsync(default);
        await to.FlushAsync(default);
        return true;
    });

    private IBusinessItemContainer PhoenixContainer(BusinessInventorySpace space) =>
        Get<ICharacterBusinessInventoryDomainService>().GetStore(Session.CharacterId, BusinessInventoryStoreKind.Item)
            .GetContainer(space, isDefault: space != BusinessInventorySpace.WornEquipment);

    internal async Task PhoenixClearAsync(bool consumesFatigue = true, bool repeat = false)
    {
        var cell = new MazeCell(0, 0);
        const int map = 100;
        var layout = new DungeonLayout(1, 0, 1, 1, cell, cell, map, 86,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(map) },
            BasisLevel: 86, ConsumesFatigue: consumesFatigue);
        var run = await WriteAsync(() => ValueTask.FromResult(Get<IDungeonRunEntryDomainService>()
            .PreparePartyEntry([new(Session.AccountId, Session.CharacterId, 0, true)], layout,
                DungeonDifficulty.Normal, DungeonCellSeed.CompleteEmpty(cell, map), DungeonRunId.New(), Now).Run));
        TestGameplay.Run(Services, () =>
        {
            Assert.NotNull(Get<IDungeonRunSettlementDomainService>().TryOpenClear(Session.CharacterId, run.RunId, run.RoomVersion));
            var slots = Enumerable.Range(0, 5).Select(index => new ClearRewardCardSlot(index, null)).ToArray();
            Assert.NotNull(Get<IDungeonRunCardDomainService>().FixClearRewardCards(Session.CharacterId, run.RunId,
                new(ClearRewardCardKind.Free, slots, 0), new(ClearRewardCardKind.Paid, slots, 0), paidFlipCost: null));
        });
        var request = new SetPlayResultRequest(new(1, 0x002E, 0, 1), ClientRankPoint: 80);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameSetPlayResultCommand(new(Connection), request)));
        if (repeat) await Get<ICommandBus>().SendAsync(new GameSetPlayResultCommand(new(Connection), request));
        Assert.True(await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, run.RunId)));
    }
}
