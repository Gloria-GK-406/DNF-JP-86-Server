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
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.PhoenixWeapon;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class PhoenixWeaponPlayTests
{
    [Fact]
    public async Task Native_exchanges_permanentize_the_weapon_and_mail_one_requiem_box()
    {
        await using var server = await StartPlayerAsync();
        await ConfigureAsync(server, server.Now.AddDays(3));
        await server.ReconnectPhoenixAsync();
        server.MoveIntoPrivateSeriaForPhoenix();
        await server.ClaimPhoenixMailAsync(Assert.Single(await server.PhoenixMailAsync()));
        await server.OpenPhoenixBoxAsync(PhoenixStarterOpening.BoxItemId, PhoenixWeaponEvent.ShortSword);
        await server.SeedPhoenixPanelProgressAsync(dailyClears: 15, totalClears: 99);
        await server.SetPhoenixReinforcementAsync(14, observe: false);
        Assert.Equal((0, 32u), await server.ClaimPhoenixClearAsync(5));
        var mail = Assert.Single(await server.PhoenixMailAsync(), message => message.Attachments.Any(
            attachment => attachment.Asset is MailAsset.Stackable { ItemId: 10005170 }));
        await server.ClaimPhoenixMailAsync(mail);

        var weapon = await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword);
        var voucher = await FindVoucherAsync();
        Assert.NotNull(voucher);
        Assert.NotNull(weapon.BusinessSlot);
        Assert.NotNull(voucher.BusinessSlot);
        var w = A21InventoryLayout.ToGameSlot(weapon.BusinessSlot.Value).Index;
        var v = A21InventoryLayout.ToGameSlot(voucher.BusinessSlot.Value).Index;

        Assert.Equal(2, await server.RedeemPhoenixPermanentAsync(w, w));
        Assert.NotNull(await FindVoucherAsync());
        Assert.Equal(0, await server.RedeemPhoenixPermanentAsync(w, v));
        Assert.Equal(2, await server.RedeemPhoenixPermanentAsync(w, v));
        Assert.Null(await FindVoucherAsync());

        await server.ReconnectPhoenixAsync();
        var permanent = await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword + 1);
        Assert.Equal(weapon.Snapshot.ItemUid, permanent.Snapshot.ItemUid);
        Assert.Equal(weapon.BusinessSlot, permanent.BusinessSlot);
        Assert.Equal(14, permanent.Snapshot.ReinforcementLevel);
        Assert.True(permanent.Snapshot.Lifetime.IsPermanent);
        Assert.True((await server.FindPhoenixProgressAsync())?.Permanent);

        server.MoveIntoPrivateSeriaForPhoenix();
        Assert.Equal(2, await server.ExchangePhoenixRequiemAsync(w));
        Assert.NotNull(await server.FindPhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, permanent.Snapshot.ItemId));
        await server.SetPhoenixReinforcementAsync(15, observe: false);
        Assert.Equal(2, await server.ExchangePhoenixRequiemAsync(v));
        Assert.Equal(0, await server.ExchangePhoenixRequiemAsync(w));
        Assert.Equal(2, await server.ExchangePhoenixRequiemAsync(w));
        Assert.Null(await server.FindPhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, permanent.Snapshot.ItemId));
        Assert.True((await server.FindPhoenixProgressAsync())?.Exchanged);
        var box = Assert.Single(await server.PhoenixMailAsync(), message => message.Attachments.Any(
            attachment => attachment.Asset is MailAsset.Stackable { ItemId: PhoenixWeaponEvent.RequiemBox, Count: 1 }));
        await server.ClaimPhoenixMailAsync(box);
        await server.OpenPhoenixBoxAsync();
        Assert.Equal(12, (await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, 101000027)).Snapshot.ReinforcementLevel);

        async Task<ItemReference?> FindVoucherAsync() =>
            await server.FindPhoenixItemAsync(BusinessInventorySpace.QuickSlot, 10005170)
            ?? await server.FindPhoenixItemAsync(BusinessInventorySpace.Consumable, 10005170);
    }

    [Fact]
    public async Task Native_clear_rewards_allow_all_six_tiers_and_only_daily_tiers_reset()
    {
        await using var server = await StartPlayerAsync();
        await ConfigureAsync(server, server.Now.AddDays(3));
        server.MoveIntoPrivateSeriaForPhoenix();
        await server.SeedPhoenixPanelProgressAsync(dailyClears: 14, totalClears: 98);
        Assert.Equal((2, 0u), await server.ClaimPhoenixClearAsync(4));
        Assert.Equal((2, 0u), await server.ClaimPhoenixClearAsync(5));
        await server.SeedPhoenixPanelProgressAsync(dailyClears: 15, totalClears: 99);
        for (var tier = 0; tier < IPhoenixWeaponDefinitionSource.ClearTierCount; tier++)
        {
            var mask = (1u << (tier + 1)) - 1;
            Assert.Equal((0, mask), await server.ClaimPhoenixClearAsync(tier));
            Assert.Equal((1, mask), await server.ClaimPhoenixClearAsync(tier));
        }
        var mail = await server.PhoenixMailAsync();
        Assert.Equal(6, mail.Count);
        var items = mail.Select(message => Assert.IsType<MailAsset.Stackable>(Assert.Single(message.Attachments).Asset).ItemId);
        Assert.Equal(5, items.Count(item => item == 10005169));
        Assert.Single(items, item => item == 10005170);
        await server.ReconnectPhoenixAsync();
        server.MoveIntoPrivateSeriaForPhoenix();
        Assert.Equal((1, 63u), await server.ClaimPhoenixClearAsync(5));
        server.Now = server.Now.AddDays(1);
        await server.SeedPhoenixPanelProgressAsync(dailyClears: 3, totalClears: 99);
        Assert.Equal((1, 32u), await server.ClaimPhoenixClearAsync(5));
        Assert.Equal((0, 33u), await server.ClaimPhoenixClearAsync(0));
    }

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
        Assert.Equal(2, (await server.PhoenixMailAsync()).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Plus_eleven_reward_is_mailed_once_from_current_or_recorded_progress(bool observe)
    {
        await using var server = await StartPlayerAsync();
        await ConfigureAsync(server, server.Now.AddDays(3));
        await server.ReconnectPhoenixAsync();
        server.MoveIntoPrivateSeriaForPhoenix();
        await server.ClaimPhoenixMailAsync(Assert.Single(await server.PhoenixMailAsync()));
        await server.OpenPhoenixBoxAsync(PhoenixStarterOpening.BoxItemId, PhoenixWeaponEvent.ShortSword);
        Assert.Equal((2, (byte)0), await server.ClaimPhoenixUpgradeAsync());

        await server.SetPhoenixReinforcementAsync(14, observe);
        if (observe) await server.SetPhoenixReinforcementAsync(4, observe: false);
        await server.ReconnectPhoenixAsync();
        Assert.Equal(1, Assert.Single(server.SelectedFrames, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x045F)[32]);
        server.MoveIntoPrivateSeriaForPhoenix();
        Assert.Equal((0, (byte)2), await server.ClaimPhoenixUpgradeAsync());
        Assert.Equal((1, (byte)2), await server.ClaimPhoenixUpgradeAsync());
        Assert.Single(await server.PhoenixMailAsync(), mail => mail.Attachments.Any(
            attachment => attachment.Asset is MailAsset.Stackable { ItemId: 10005171, Count: 1 }));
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

        await server.SetPhoenixRoleAsync(job: 1, level: 19);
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
    public async Task Player_opens_starter_box_and_earns_requiem_box()
    {
        await using var server = await StartPlayerAsync();
        Assert.Contains("当前未开放", await server.PhoenixChatAsync("short"));
        var ends = server.Now.AddDays(3);
        await ConfigureAsync(server, ends);
        Assert.Contains("重新进入游戏", await server.PhoenixChatAsync());
        await server.ReconnectPhoenixAsync();
        Assert.Contains("请查收邮箱", await server.PhoenixChatAsync());
        var firstMail = Assert.Single(await server.PhoenixMailAsync());
        Assert.Equal(PhoenixStarterOpening.BoxItemId, Assert.IsType<MailAsset.Stackable>(Assert.Single(firstMail.Attachments).Asset).ItemId);
        await server.ClaimPhoenixMailAsync(firstMail);

        var eventId = PhoenixWeaponEvent.Definition.EventId;
        using (var response = await server.ChangeAsGmAsync(new(eventId, 4, "disable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        await server.OpenPhoenixBoxAsync(PhoenixStarterOpening.BoxItemId, PhoenixWeaponEvent.ShortSword);
        Assert.Null(await server.FindPhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword));
        Assert.Null(await server.FindPhoenixProgressAsync());
        using (var response = await server.ChangeAsGmAsync(new(eventId, 5, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();

        await server.OpenPhoenixBoxAsync(PhoenixStarterOpening.BoxItemId, PhoenixWeaponEvent.ShortSword);
        var starter = await server.PhoenixItemAsync(BusinessInventorySpace.CarriedEquipment, PhoenixWeaponEvent.ShortSword);
        Assert.NotNull(starter.Snapshot.ItemUid);
        Assert.Equal(starter.Snapshot.ItemUid, (await server.FindPhoenixProgressAsync())?.WeaponIdentity);
        Assert.Equal(ends.ToUnixTimeSeconds(), starter.Snapshot.Lifetime.Deadline);
        Assert.Contains("需要累计", await server.PhoenixChatAsync("permanent"));

        await server.PhoenixClearAsync(repeat: true, cycle: true); // Registered weapon is in the carried equipment bag.
        Assert.Contains("累计 1/3", await server.PhoenixChatAsync());
        await server.MovePhoenixWeaponAsync(wear: true);
        await server.PhoenixClearAsync(consumesFatigue: false);
        Assert.Contains("累计 1/3", await server.PhoenixChatAsync());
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
    public async Task First_character_gets_the_only_starter_box_even_below_level_twenty()
    {
        await using var server = await StartPlayerAsync();
        var ends = server.Now.AddDays(1);
        await ConfigureAsync(server, ends);
        await server.SetPhoenixRoleAsync(job: 1, level: 1);
        Assert.Empty(await server.PhoenixMailAsync());
        await server.ReconnectPhoenixAsync();
        Assert.Contains("请查收邮箱", await server.PhoenixChatAsync("katana"));
        Assert.Single(await server.PhoenixMailAsync());
        Assert.Null(await server.FindPhoenixProgressAsync());
        await server.SelectOtherPhoenixCharacterAsync(throughEntry: true);
        Assert.Contains("另一位角色", await server.PhoenixChatAsync());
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
            services.AddSessionEntryParticipant<PhoenixStarterEntryParticipant>();
            services.AddSingleton<IGuildEconomySource, NoGuildEconomy>();
            services.AddSingleton<IEquipmentSlotDefinitionSource, PhoenixWornSlots>();
            services.AddSingleton<IItemUseRuleDefinitionSource, PhoenixItemUse>();
            services.AddSingleton<IPhoenixWeaponDefinitionSource, PhoenixWeaponFixture>();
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
            ValueTask.FromResult<ItemUseRule?>(itemId is PhoenixWeaponEvent.RequiemBox or PhoenixStarterOpening.BoxItemId
                ? new(true, 0, 0, 1, ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere) : null);
    }

    private sealed class PhoenixWornSlots : IEquipmentSlotDefinitionSource
    {
        public ValueTask<BusinessSlot?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<BusinessSlot?>(itemId is 401000003 or 401000004 or 401010003 or 401010004 or 101000027
                ? new(BusinessInventorySpace.WornEquipment, 0) : null);
    }

    private sealed class PhoenixWeaponFixture : IPhoenixWeaponDefinitionSource
    {
        public IReadOnlyList<PhoenixLevelReward> ReadLevels() => [new(20, 10005152), new(35, 10005153)];
        public IReadOnlyList<PhoenixClearReward> ReadClearRewards() =>
            [new(3, 10005169), new(6, 10005169), new(9, 10005169), new(12, 10005169), new(15, 10005169), new(99, 10005170)];
        public PhoenixLevelReward? ReadUpgradeReward() => new(11, 10005171);
        public int? ReadPermanentVoucher() => 10005170;
        public bool HasWeaponPair(int temporaryTemplate) => temporaryTemplate is PhoenixWeaponEvent.ShortSword or PhoenixWeaponEvent.Katana;
    }
}

public sealed class PhoenixWeaponArchiveTests
{
    [PvfFact]
    public async Task Active_archive_resolves_all_native_phoenix_level_reward_boxes()
    {
        using var host = ProductionComposition.Build();
        var rewards = host.Provider.GetRequiredService<IPhoenixWeaponDefinitionSource>().ReadLevels();
        Assert.Equal([20, 35, 41, 51, 61, 66, 71], rewards.Select(reward => reward.RequiredLevel));
        Assert.Equal(Enumerable.Range(10005152, 7), rewards.Select(reward => reward.ItemId));
        var placements = host.Provider.GetRequiredService<IItemPlacementRuleService>();
        foreach (var reward in rewards)
            Assert.NotNull(await placements.PlacementForAsync(reward.ItemId, default));
        Assert.Equal(new PhoenixLevelReward(11, 10005171),
            host.Provider.GetRequiredService<IPhoenixWeaponDefinitionSource>().ReadUpgradeReward());
        Assert.NotNull(await placements.PlacementForAsync(10005171, default));
        var clears = host.Provider.GetRequiredService<IPhoenixWeaponDefinitionSource>().ReadClearRewards();
        Assert.Equal([3, 6, 9, 12, 15, 99], clears.Select(reward => reward.RequiredClears));
        Assert.Equal([10005169, 10005169, 10005169, 10005169, 10005169, 10005170], clears.Select(reward => reward.ItemId));
        Assert.Equal(10005170, host.Provider.GetRequiredService<IPhoenixWeaponDefinitionSource>().ReadPermanentVoucher());
    }

    [PvfFact]
    public async Task Active_archive_resolves_phoenix_weapon_pairs_and_selected_plus_twelve_reward()
    {
        using var host = ProductionComposition.Build();
        var activity = host.Provider.GetRequiredService<PhoenixWeaponEvent>();
        var availability = await activity.CheckAvailabilityAsync(PhoenixWeaponEvent.Definition.InitialConfiguration, true, default);
        Assert.Null(availability.UnavailableReason);

        var packages = host.Provider.GetRequiredService<IPackageOpeningDefinitionSource>();
        var starter = await packages.GetAsync(PhoenixStarterOpening.BoxItemId, default);
        Assert.NotNull(starter);
        Assert.Equal(OpeningPackageKind.Selection, starter.Kind);
        var definitions = host.Provider.GetRequiredService<IPhoenixWeaponDefinitionSource>();
        Assert.All(starter.Categories.SelectMany(category => category.Rewards), reward => Assert.True(definitions.HasWeaponPair(reward.ItemId)));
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

    internal Task SeedPhoenixPanelProgressAsync(int dailyClears = 3, int totalClears = 9) => WriteAsync(async () =>
    {
        var configuration = await Get<IEventPersistence>().ConfigurationAsync(PhoenixWeaponEvent.Definition.EventId, default);
        Assert.NotNull(configuration);
        var day = Get<IDailyResetRuleService>().PeriodDay(Now).DayNumber;
        await Get<IPhoenixWeaponPersistence>().SaveAsync(configuration.SeasonId, Session.AccountId,
            new(Session.CharacterId, new(1), PhoenixWeaponEvent.ShortSword, totalClears, day, dailyClears, 0, false, false), default);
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

    internal async Task SelectOtherPhoenixCharacterAsync(bool throughEntry = false)
    {
        var experience = Get<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        await host.ExecuteAsync($"UPDATE characters SET name_bytes=X'4F74686572',job=0,level=86,exp={experience} WHERE character_id=47;");
        GmTestPlayers.Cleanup(host, Session);
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        if (throughEntry)
        {
            Assert.True(await Get<ICommandBus>().SendAsync(new GameSelectCharacterCommand(new(Connection),
                new SelectCharacterRequest(new(1, 0x0004, 0, 1), RosterIndex: 1))));
            Assert.True(Get<ISelectedSessionDomainService>().TryGetInWorld(new CharacterId(47), out var entered));
            session = entered;
            return;
        }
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
        var frames = await ClaimPhoenixRewardAsync(1, tier);
        return (frames.Outcome, BinaryPrimitives.ReadUInt32LittleEndian(frames.Panel.AsSpan(24)));
    }

    internal async Task<(int Outcome, byte UpgradeState)> ClaimPhoenixUpgradeAsync()
    {
        var frames = await ClaimPhoenixRewardAsync(3, 0);
        return (frames.Outcome, frames.Panel[32]);
    }

    internal async Task<(int Outcome, uint ClearMask)> ClaimPhoenixClearAsync(int tier)
    {
        var frames = await ClaimPhoenixRewardAsync(2, tier);
        return (frames.Outcome, BinaryPrimitives.ReadUInt32LittleEndian(frames.Panel.AsSpan(28)));
    }

    internal async Task<int> RedeemPhoenixPermanentAsync(int weaponSlot, int voucherSlot)
    {
        var body = new byte[22];
        body.AsSpan(0, 14).Fill(0xCD);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), weaponSlot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), voucherSlot);
        await DispatchPhoenixFrameAsync(0x0424, body);
        return ReadPhoenixExchangeStatus(0x0424);
    }

    internal async Task<int> ExchangePhoenixRequiemAsync(int weaponSlot)
    {
        var body = new byte[18];
        body.AsSpan(0, 14).Fill(0xCD);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), weaponSlot);
        await DispatchPhoenixFrameAsync(0x0425, body);
        return ReadPhoenixExchangeStatus(0x0425);
    }

    private int ReadPhoenixExchangeStatus(ushort opcode)
    {
        var ack = Assert.Single(SelectedFrames, frame => frame[0] == 1
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == opcode);
        Assert.Equal(20, ack.Length);
        Assert.Equal(1, ack[15]);
        return BinaryPrimitives.ReadInt32LittleEndian(ack.AsSpan(16));
    }

    internal Task SetPhoenixReinforcementAsync(byte level, bool observe) => WriteAsync(async () =>
    {
        var configuration = await Get<IEventPersistence>().ConfigurationAsync(PhoenixWeaponEvent.Definition.EventId, default);
        Assert.NotNull(configuration);
        var progress = await Get<IPhoenixWeaponPersistence>().FindAsync(configuration.SeasonId, Session.AccountId, default);
        Assert.NotNull(progress);
        var weapon = await Get<IEquipmentDomainService>().Of(Session.CharacterId).FindAsync(progress.WeaponIdentity.Value, default);
        Assert.NotNull(weapon);
        var previous = (await weapon.ReadAsync(default)).Snapshot.ReinforcementLevel;
        var upgraded = await weapon.SetReinforcementLevelAsync(level, default);
        if (observe)
            await Get<IPhoenixWeaponDomainService>().RecordReinforcementAsync(new(Session.AccountId, Session.CharacterId,
                upgraded.Snapshot.ItemUid!.Value, upgraded.Snapshot.ItemId, previous, upgraded.Snapshot.ReinforcementLevel, Now), default);
        return true;
    });

    private async Task<(int Outcome, byte[] Panel)> ClaimPhoenixRewardAsync(int group, int tier)
    {
        var body = new byte[22];
        body.AsSpan(0, 14).Fill(0xCD);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), group);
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
        return (BinaryPrimitives.ReadInt32LittleEndian(frames[ack].AsSpan(16)), frames[panel]);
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

    internal async Task OpenPhoenixBoxAsync(int boxId = PhoenixWeaponEvent.RequiemBox, int selected = 101000027)
    {
        var box = await FindPhoenixItemAsync(BusinessInventorySpace.QuickSlot, boxId)
            ?? await PhoenixItemAsync(BusinessInventorySpace.Consumable, boxId);
        var game = A21InventoryLayout.ToGameSlot(box.BusinessSlot!.Value);
        var body = new byte[9]; // slot, category 0/0, selected ID, no avatar options
        BinaryPrimitives.WriteInt16LittleEndian(body, checked((short)game.Index));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), selected);
        await DispatchPhoenixFrameAsync(0x00A0, body);
    }

    internal async Task<PhoenixWeaponProgress?> FindPhoenixProgressAsync()
    {
        var configuration = await Get<IEventPersistence>().ConfigurationAsync(PhoenixWeaponEvent.Definition.EventId, default);
        Assert.NotNull(configuration);
        return await Get<IPhoenixWeaponPersistence>().FindAsync(configuration.SeasonId, Session.AccountId, default);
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

    internal async Task PhoenixClearAsync(bool consumesFatigue = true, bool repeat = false, bool cycle = false)
    {
        var cell = new MazeCell(0, 0);
        const int map = 100;
        var layout = new DungeonLayout(1, 0, 1, 1, cell, cell, map, 86,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(map) },
            BasisLevel: 86, Purpose: cycle ? new(DungeonRunPurposeKind.Cycle, 15087, null) : DungeonRunPurpose.Ordinary,
            ConsumesFatigue: consumesFatigue);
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
        await DeliverClearFactsAsync();
        Assert.True(await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, run.RunId)));
    }
}
