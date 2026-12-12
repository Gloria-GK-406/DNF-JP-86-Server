using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.BuyItem;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Protocol.Game.Snorkeling;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game;

public sealed class SnorkelingTests
{
    [Fact]
    public Task Earned_coral_buys_and_uses_a_ticket_through_registered_game_messages() => ExerciseShopAsync(null);

    [SnorkelingPvfTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task Generated_phase_archive_supports_the_full_player_loop(int phase)
    {
        var directory = Environment.GetEnvironmentVariable(SnorkelingPvfTheory.DirectoryVariable)
            ?? throw new InvalidOperationException("The generated phase PVF directory is required.");
        var archive = Path.GetFullPath(Path.Combine(directory, $"Script.snorkeling-phase-{phase}.pvf"));
        Assert.True(File.Exists(archive), $"Generated PVF for phase {phase} not found: {archive}");
        return ExerciseShopAsync(archive, phase);
    }

    private static async Task ExerciseShopAsync(string? archive, int phase = 1)
    {
        var now = new DateTimeOffset(2035, 7, 10, 8, 0, 0, TimeSpan.FromHours(8));
        var clock = new TestClock(now);
        var content = new Content();
        await using var host = await GmTestHost.StartAsync(clock: clock, realContent: archive is not null,
            configuration: archive is null ? null : new Dictionary<string, string?> { ["Pvf:ArchivePath"] = archive },
            configureServices: services =>
            {
                RecordedOutbound.AddTo(services);
                services.AddSingleton(TestRequired.Absent<ICharacterSkillPointDomainService>((method, _) =>
                    method.Name == nameof(ICharacterSkillPointDomainService.RemainingAsync)
                        ? ValueTask.FromResult<CharacterSkillProtocolMirrorState?>(new(321, 0, 0, 0)) : null));
                services.AddSingleton(TestRequired.Absent<IQuestProgressDomainService>((method, _) =>
                    method.Name == nameof(IQuestProgressDomainService.ReportAsync)
                        ? ValueTask.FromResult(new QuestProgressReport(null, [], null)) : null));
                if (archive is null)
                {
                    services.AddSingleton<INpcShopDefinitionSource>(content);
                    services.AddSingleton<IItemPlacementDefinitionSource>(content);
                    services.AddSingleton<ITownDefinitionSource>(content);
                    services.AddSingleton(TestRequired.Absent<ICharacterItemUseDomainService>((method, _) =>
                        method.Name == nameof(ICharacterItemUseDomainService.CanUseAtAsync)
                            ? ValueTask.FromResult(ItemUsability.Allowed) : null));
                }
            });
        await GmTestPlayers.SeedAsync(host);
        var sp = host.Services;
        if (archive is not null)
        {
            var towns = sp.GetRequiredService<ITownDefinitionSource>();
            foreach (var townId in new[] { 2, 22 })
            {
                var room = (await towns.GetAsync(townId, default))?.AreaAt(0);
                Assert.NotNull(room);
                Assert.Contains(SnorkelingContent.NpcId, await towns.GetNpcIdsAsync(room.MapPath, default));
            }
        }
        var dispatcher = sp.GetRequiredService<INetworkMessageDispatcher>();
        var outbound = sp.GetRequiredService<RecordedOutbound>();
        var management = sp.GetRequiredService<IEventManagementDomainService>();
        var snorkeling = sp.GetRequiredService<ISnorkelingDomainService>();
        var account = new AccountId(1);
        var eventId = SnorkelingEvent.Definition.EventId;
        var ticket = SnorkelingContent.ChanceTicket(phase);
        var coral = SnorkelingContent.Coral(phase);
        var mailbox = TestUseCase.Mailbox(sp);
        const int port = 17200;
        var user = await GmTestPlayers.ConnectAsync(host, 1, port);
        var session = GmTestPlayers.Publish(host, user, 1, 1, port);
        var locations = sp.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        BindMain(sp, session.CharacterId);
        BindContainer(sp, session.CharacterId, InventoryContainerType.Pet, 0);
        var connections = outbound.Connections;
        connections.Add(user.Connection);
        ushort sequence = 0;
        var changes = new EventChange(eventId, 0, "configure", "浮潜", "浮潜", "", "", "",
            now.AddDays(-1), now.AddDays(14), JsonSerializer.SerializeToElement(new { phase }));

        Assert.Equal(0, (await Buy(ticket))[15]);
        await Change(changes);
        if (archive is null)
        {
            content.StaticShark = false;
            var preflight = await TestUseCase.ReadAsync(sp, () => management.ListAsync(clock.Now, default));
            Assert.Contains("静态点位", Assert.Single(preflight.Entries, item => item.EventId == eventId).UnavailableReason);
            content.StaticShark = true;
        }
        TestGameplay.Run(sp, () => locations.CrossInto(session, new TownAreaKey(11, 22, 0), 205, 339, true));
        await AssertNativeVisibility(active: false);
        await Change(new(eventId, 1, "enable"));
        await AssertNativeVisibility(active: true);
        Assert.Equal(1, (await Dive(0))[24]);
        Assert.Equal(1, (await Dive(1))[15]);
        Assert.Equal(1, (await Dive(1))[15]);
        Assert.Equal(0, (await Dive(1))[15]);
        await ClaimCoral(2);
        Assert.Equal(6, await Held(coral));
        TestGameplay.Run(sp, () => locations.CrossInto(session, new TownAreaKey(11, 22, 2), 1009, 347, true));
        Assert.Equal(0, (await Buy(ticket))[15]);
        Assert.Equal(6, await Held(coral));
        TestGameplay.Run(sp, () => locations.CrossInto(session, new TownAreaKey(11, 22, 0), 205, 339, true));
        await Buy(ticket, fresh: false);
        Assert.Equal(6, await Held(coral));
        Assert.Equal(0, await Held(ticket));
        Assert.Equal(1, (await Buy(ticket))[15]);
        Assert.Equal(3, await Held(coral));
        Assert.Equal(1, await Held(ticket));
        await AssertDailyLimit(ticket);
        await Use(ticket, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.ChanceAction);
        Assert.Equal(0, await Held(ticket));
        Assert.Equal(1, (await snorkeling.ReadAsync(account, clock.Now, default))!.Remaining);
        Assert.Equal(1, (await Dive(1))[15]);
        await ClaimCoral(1);
        Assert.Equal(6, await Held(coral));
        Assert.Equal(1, (await Buy(SnorkelingContent.UpgradeTicket))[15]);
        Assert.Equal(2, await Held(coral));
        await Use(SnorkelingContent.UpgradeTicket, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.UpgradeAction);
        Assert.Equal(1, (await snorkeling.ReadAsync(account, clock.Now, default))!.EquipmentLevel);

        if (archive is null)
        {
            content.Phase = 2;
            await Change(changes with { ExpectedRevision = 2, Parameters = JsonSerializer.SerializeToElement(new { phase = 2 }) });
            await AssertDailyLimit(SnorkelingContent.ChanceTicket(2));
            content.Phase = 1;
            await Change(changes with { ExpectedRevision = 3 });
        }
        clock.Now = now.AddDays(1);
        var state = await snorkeling.ReadAsync(account, clock.Now, default);
        Assert.Equal(2, state!.Remaining);
        Assert.Equal(3, state.TotalDives);
        var offerState = await TestUseCase.ReadAsync(sp, () => sp.GetRequiredService<INpcShopDomainService>()
            .PurchaseCountsAsync(session, SnorkelingContent.NpcId, clock.Now, default));
        Assert.DoesNotContain(offerState.Counts, count => count.ItemId == ticket);
        Assert.Equal(1, (await Dive(1))[15]);
        var fish = Assert.Single((await mailbox.InboxAsync(session.CharacterId)).SelectMany(m => m.Attachments),
            attachment => attachment.Asset is MailAsset.Stackable { ItemId: 490002350, Count: 1 });
        Assert.False(fish.Claimed);
        if (archive is not null)
        {
            await Claim(fish);
            var body = new byte[2];
            var fishSlot = await SlotOf(490002350);
            BinaryPrimitives.WriteInt16LittleEndian(body, fishSlot);
            await Send(0x00A0, body);
            Assert.Equal(0, await Held(490002350));
            Assert.Equal(5, await Held(coral));
            Assert.Equal(1, (await Buy(ticket))[15]);
            Assert.Equal(2, await Held(coral));
        }

        var revision = archive is null ? 4 : 2;
        await Change(new(eventId, revision, "disable"));
        await AssertNativeVisibility(active: false);
        Assert.Equal(0, (await Buy(ticket))[15]);
        await Change(new(eventId, revision + 1, "enable"));
        await AssertNativeVisibility(active: true);
        clock.Now = now.AddDays(14);
        await AssertNativeVisibility(active: false);
        Assert.Equal(0, (await Buy(ticket))[15]);

        async Task AssertNativeVisibility(bool active)
        {
            var entries = await TestUseCase.ReadAsync(sp, () => management.GetEventInfoListAsync(account, clock.Now, default));
            Assert.Equal(active, entries.Any(entry => entry.EventId == eventId));
            var visibility = sp.GetRequiredService<IActivityTownNpcDomainService>();
            var displays = await TestUseCase.ReadAsync(sp, () => visibility.ReadDisplaysAsync(22, 0, eventId, clock.Now, default));
            Assert.DoesNotContain(displays, display => display.Placement.Position.NpcId == SnorkelingContent.NpcId);
        }

        Task<ManagedEventList> Change(EventChange change) =>
            TestGameplay.RunAsync(sp, () => TestUseCase.RunAsync(sp, () => management.ChangeAsync(change, "test", clock.Now, default)));

        ValueTask<IReadOnlyList<ItemReference>> Inventory() => sp.GetRequiredService<ICharacterContainerDomainService>()
            .GetContainer(session.CharacterId, InventoryContainerType.Main).GetAllAsync(default);

        async ValueTask<int> Held(int item) => (await Inventory()).Where(x => x.ItemId == item).Sum(x => x.Count);

        async ValueTask<short> SlotOf(int item) =>
            checked((short)Assert.Single(await Inventory(), x => x.ItemId == item).StorageSlotIndex);

        async Task<byte[]> Send(ushort type, byte[] body, bool fresh = true)
        {
            var registration = Assert.Single(sp.GetServices<GameMessageDecoderRegistration>(), r => r.Selector == 1 && r.Type == type);
            var decoder = (IGameMessageDecoder)sp.GetRequiredService(registration.DecoderType);
            var metadata = new GameMessageMetadata(1, type, 0, ++sequence) { InboundOrdinal = sequence, SequenceIsFresh = fresh };
            var message = decoder.Decode(metadata.WithRawBody(body), body);
            Assert.NotNull(message);
            var first = outbound.Frames.Count;
            await dispatcher.DispatchAsync(new(user.Connection), message, default);
            var frames = outbound.Frames.Skip(first).Where(frame => frame[0] == 1
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type).ToArray();
            if (!fresh) { Assert.Empty(frames); return []; }
            return Assert.Single(frames);
        }

        Task<byte[]> Dive(uint action)
        {
            var body = new byte[18];
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), action);
            return Send(0x04DF, body);
        }

        Task<byte[]> Buy(int item, bool fresh = true)
        {
            var body = new byte[16];
            BinaryPrimitives.WriteInt32LittleEndian(body, item);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 1);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), SnorkelingContent.ShopId);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), SnorkelingContent.NpcId);
            return Send(0x0015, body, fresh);
        }

        async Task AssertDailyLimit(int item)
        {
            var response = await Buy(item);
            Assert.Equal(0, response[15]);
            Assert.Equal(GameBuyItemCommandHandler.ErrorCode(NpcShopRejection.PurchaseLimitReached), response[16]);
        }

        async Task Use(int item, uint action)
        {
            var body = new byte[19];
            var slot = await SlotOf(item);
            BinaryPrimitives.WriteInt16LittleEndian(body, slot);
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(7), action);
            Assert.Equal(1, (await Send(0x0204, body))[15]);
        }

        async Task ClaimCoral(int expected)
        {
            var attachments = (await mailbox.InboxAsync(session.CharacterId)).SelectMany(m => m.Attachments)
                .Where(a => !a.Claimed && a.Asset is MailAsset.Stackable reward && reward.ItemId == coral).ToArray();
            Assert.Equal(expected, attachments.Length);
            foreach (var attachment in attachments) await Claim(attachment);
        }

        async Task Claim(MailAttachment attachment)
        {
            var body = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(body, checked(0x40000000u + (uint)attachment.Id));
            Assert.Equal(1, (await Send(0x005F, body))[15]);
        }
    }

    [Fact]
    public async Task Dives_are_account_wide_reset_daily_and_pay_the_milestone_once()
    {
        var now = new DateTimeOffset(2035, 7, 10, 8, 0, 0, TimeSpan.FromHours(8));
        var clock = new TestClock(now);
        var content = new Content();
        await using var host = await GmTestHost.StartAsync(clock: clock, configureServices: services =>
        {
            services.AddSingleton<INpcShopDefinitionSource>(content);
            services.AddSingleton<IDungeonDefinitionSource>(content);
            services.AddSingleton<IItemPlacementDefinitionSource>(content);
            services.AddSingleton<ITownDefinitionSource>(content);
            services.AddSingleton(TestRequired.Absent<ICharacterItemUseDomainService>((method, _) =>
                method.Name == nameof(ICharacterItemUseDomainService.CanUseAtAsync)
                    ? ValueTask.FromResult(ItemUsability.Allowed) : null));
        });
        await GmTestPlayers.SeedAsync(host);
        await SeedTicket(host, 1, 65, SnorkelingContent.ChanceTicket(1), 2);
        await SeedTicket(host, 1, 66, SnorkelingContent.ChanceTicket(2), 1);
        await SeedTicket(host, 47, 65, SnorkelingContent.UpgradeTicket, 5);
        var sp = host.Services;
        var management = sp.GetRequiredService<IEventManagementDomainService>();
        var snorkeling = sp.GetRequiredService<ISnorkelingDomainService>();
        var commands = sp.GetRequiredService<ICommandBus>();
        var mailbox = TestUseCase.Mailbox(sp);
        var eventId = SnorkelingEvent.Definition.EventId;
        var account = new AccountId(1);
        var changes = new EventChange(eventId, 0, "configure", "浮潜", "浮潜", "", "", "",
            now.AddDays(-1), now.AddDays(14), JsonSerializer.SerializeToElement(new { phase = 1 }));
        Task<T> Write<T>(Func<ValueTask<T>> action) => TestGameplay.RunAsync(sp, () => TestUseCase.RunAsync(sp, action));
        Task Clear(Guid run, int level = 86) => Write(async () =>
        {
            await snorkeling.RecordClearAsync(account, run, 100, level, clock.Now, default);
            return true;
        });
        ValueTask<SnorkelingState?> Read(AccountId who) => snorkeling.ReadAsync(who, clock.Now, default);

        Assert.Null(await Read(account));
        await Write(() => management.ChangeAsync(changes, "test", clock.Now, default));
        await Write(() => management.ChangeAsync(new(eventId, 1, "enable"), "test", clock.Now, default));
        var calendar = Assert.Single(await management.GetEventInfoListAsync(account, clock.Now, default), e => e.EventId == eventId);
        var wire = EventInformationPayloadCodec.Encode([calendar]);
        var extra = wire.Length - 51;
        Assert.Equal(1, wire[extra]);
        Assert.Equal(eventId, BinaryPrimitives.ReadUInt16LittleEndian(wire.AsSpan(extra + 1)));
        Assert.Equal(10u, BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(extra + 3)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(extra + 7)));
        Assert.Equal((uint)SnorkelingContent.MilestoneItem, BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(extra + 11)));

        const int port = 17200;
        var user = await GmTestPlayers.ConnectAsync(host, 1, port);
        var session = GmTestPlayers.Publish(host, user, 1, 1, port);
        BindMain(sp, session.CharacterId);
        Task<bool> Send(uint action, bool fresh = true) => commands.SendAsync(new GameSnorkelingCommand(new(user.Connection),
            new(new(1, 0x04DF, 0, 1) { InboundOrdinal = 1, SequenceIsFresh = fresh }, action))).AsTask();
        ushort sequence = 10;
        Task<bool> Use(short slot, uint action)
        {
            var body = new byte[19];
            BinaryPrimitives.WriteInt16LittleEndian(body, slot);
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(7), action);
            var metadata = new GameMessageMetadata(1, 0x0204, 0, ++sequence)
                { InboundOrdinal = sequence, SequenceIsFresh = true };
            return commands.SendAsync(new GameQuestClearCouponCommand(new(user.Connection),
                QuestClearCouponPayloadCodec.Decode(metadata.WithRawBody(body), body))).AsTask();
        }
        Assert.True(await Send(0));
        Assert.False(await Send(1, fresh: false));
        Assert.Equal(2, (await Read(account))!.Remaining);
        Assert.True(await Send(1));
        Assert.True(await Send(1));
        Assert.False(await Send(1));

        var run = Guid.NewGuid();
        await Clear(run);
        await Clear(run);
        await Clear(Guid.NewGuid(), level: 60);
        Assert.Equal(1, (await Read(account))!.RecommendedClears);
        Assert.Equal(0, (await Read(account))!.Remaining);
        await Clear(Guid.NewGuid());
        Assert.Equal(1, (await Read(account))!.Remaining);
        for (var i = 0; i < 8; i++) await Clear(Guid.NewGuid());
        var day = (await Read(account))!;
        Assert.Equal(6, day.RecommendedClears);
        Assert.Equal(3, day.Remaining);
        Assert.False(await Use(66, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.ChanceAction));
        Assert.True(await Use(65, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.ChanceAction));
        Assert.False(await Use(65, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.ChanceAction));

        GmTestPlayers.Cleanup(host, session);
        user = await GmTestPlayers.ConnectAsync(host, 1, port);
        session = GmTestPlayers.Publish(host, user, 1, 47, port);
        BindMain(sp, session.CharacterId);
        Assert.Equal(4, (await Read(account))!.Remaining);
        Assert.Equal(2, (await Read(new(2)))!.Remaining);
        for (var i = 0; i < 4; i++) Assert.True(await Send(1));
        Assert.False(await Send(1));
        Assert.Equal(6, (await Read(account))!.DivesToday);
        Assert.Equal(4, (await mailbox.InboxAsync(session.CharacterId)).Count);

        clock.Now = now.AddDays(1);
        Assert.Equal(2, (await Read(account))!.Remaining);
        Assert.Equal(6, (await Read(account))!.TotalDives);
        content.Phase = 2;
        Assert.Null(await Read(account)); // The active configuration and archive disagree until phase is changed.
        await Write(() => management.ChangeAsync(changes with { ExpectedRevision = 2,
            Parameters = JsonSerializer.SerializeToElement(new { phase = 2 }) }, "test", clock.Now, default));
        Assert.Equal(6, (await Read(account))!.TotalDives);
        for (var i = 0; i < 2; i++) Assert.True(await Send(1));

        clock.Now = now.AddDays(2);
        Assert.True(await Send(1));
        content.MilestoneAvailable = false;
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await Write(() => snorkeling.DiveAsync(session, clock.Now, default)));
        Assert.Equal(9, (await Read(account))!.TotalDives);
        content.MilestoneAvailable = true;
        Assert.True(await Send(1));
        clock.Now = now.AddDays(3);
        Assert.True(await Send(1));
        var mail = await mailbox.InboxAsync(session.CharacterId);
        Assert.Single(mail.SelectMany(letter => letter.Attachments),
            a => a.Asset is MailAsset.Stackable { ItemId: SnorkelingContent.MilestoneItem, Count: 1 });
        Assert.Equal(5, mail.SelectMany(letter => letter.Attachments)
            .Count(a => a.Asset is MailAsset.Stackable { ItemId: 490002345, Count: 3 }));
        Assert.Equal(11, (await Read(account))!.TotalDives);

        for (var i = 0; i < 4; i++) Assert.True(await Use(65, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.UpgradeAction));
        Assert.False(await Use(65, Dfo.Server.Protocol.Game.Snorkeling.SnorkelingTicketCoupon.UpgradeAction));
        Assert.Equal(4, (await Read(account))!.EquipmentLevel);
        Assert.Equal(0, (await Read(new(2)))!.EquipmentLevel);
        await Write(() => management.ChangeAsync(new(eventId, 3, "disable"), "test", clock.Now, default));
        Assert.False(await Send(0));
    }

    private static void BindMain(IServiceProvider services, CharacterId character)
        => BindContainer(services, character, InventoryContainerType.Main, 56);

    private static void BindContainer(IServiceProvider services, CharacterId character, InventoryContainerType type, ushort parameter) =>
        TestGameplay.Run(services, () => services.GetRequiredService<ICharacterContainerDomainService>().Register(character,
            new PersistentItemContainer(ContainerId.ForCharacter(character, type),
                new(type, parameter), services.GetRequiredService<IItemDomainStore>(),
                services.GetRequiredService<IDomainTransactionAccessor>(), services.GetRequiredService<IItemPlacementRuleService>(),
                services.GetRequiredService<IItemSlotRuleService>())));

    private static Task SeedTicket(GmTestHost host, int character, int slot, int item, int count)
    {
        var core = new byte[82];
        core[0] = 2;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), item);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), count);
        return host.ExecuteAsync($"""
            INSERT INTO items(item_core) VALUES(X'{Convert.ToHexString(core)}');
            INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
            VALUES('character',{character},0,{slot},'template',{item},last_insert_rowid(),{count});
            """);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Native_open_ack_forces_outfit_and_state_has_the_captured_layout()
    {
        var reply = Assert.Single(new SnorkelingResponseEncoder().Encode(new SnorkelingResponse(true, 0)));
        Assert.Equal(1, reply[15 + 9]);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(reply.AsSpan(15 + 10)));
        var state = new SnorkelingStateMessage(new(TotalDives: 8, Remaining: 3, RecommendedClears: 4, DivesToday: 2, EquipmentLevel: 0)).EncodeBody();
        Assert.Equal(37, state.Length);
        Assert.Equal(SnorkelingEvent.Definition.EventId, BinaryPrimitives.ReadInt32LittleEndian(state));
        Assert.Equal(0, state[4]);
        Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(5)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(9)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(13)));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(21)));
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(SnorkelingCatch.Coral, 5)]
    [InlineData(SnorkelingCatch.FirstFish, 6)]
    [InlineData(SnorkelingCatch.SecondFish, 7)]
    [InlineData(SnorkelingCatch.ThirdFish, 8)]
    [InlineData(SnorkelingCatch.FourthFish, 9)]
    public void Dive_ack_maps_the_catch_to_its_client_animation(SnorkelingCatch caught, int expected)
    {
        var frame = Assert.Single(new SnorkelingResponseEncoder().Encode(new SnorkelingResponse(true, 1, caught)));
        Assert.Equal(expected, BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(15 + 10)));
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(2, 0, 999, 9, SnorkelingCatch.Coral, 490002345, 3)]
    [InlineData(1, 4, 349, 9, SnorkelingCatch.FirstFish, 490002350, 1)]
    [InlineData(1, 4, 350, 10, SnorkelingCatch.SecondFish, 490002351, 1)]
    [InlineData(1, 4, 950, 11, SnorkelingCatch.ThirdFish, 490002352, 1)]
    [InlineData(1, 4, 995, 11, SnorkelingCatch.FourthFish, 490002353, 1)]
    public void Dive_rules_choose_catch_and_rewards(int phase, int level, int roll, int totalDives,
        SnorkelingCatch expectedCatch, int itemId, int quantity)
    {
        var (caught, grants) = SnorkelingRuleService.DrawReward(phase, level, totalDives, roll);
        Assert.Equal(expectedCatch, caught);
        Assert.Equal(new ItemDeliveryGrant(itemId, quantity), grants[0]);
        Assert.Equal(totalDives == 10 ? 2 : 1, grants.Count);
        if (totalDives == 10)
            Assert.Equal(new ItemDeliveryGrant(490002424, 1), grants[1]);
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Content : INpcShopDefinitionSource, IDungeonDefinitionSource, IItemPlacementDefinitionSource, ITownDefinitionSource
    {
        public int Phase { get; set; } = 1;
        public bool MilestoneAvailable { get; set; } = true;
        public bool StaticShark { get; set; } = true;

        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([]);

        ValueTask<TownDefinition?> ITownDefinitionSource.GetAsync(int townId, CancellationToken ct) =>
            ValueTask.FromResult<TownDefinition?>(null);

        public ValueTask<MapGeometry?> GetMapGeometryAsync(string path, CancellationToken ct) =>
            ValueTask.FromResult<MapGeometry?>(path is SnorkelingContent.SharkRegularMapPath or SnorkelingContent.SharkAlternateMapPath
                ? new([], []) { NpcPositions = StaticShark ? [new(205, 339) { NpcId = SnorkelingContent.NpcId }] : [] }
                : null);

        public ValueTask<NpcShopDefinition?> GetShopAsync(int npcId, CancellationToken ct) =>
            ValueTask.FromResult<NpcShopDefinition?>(new(npcId, SnorkelingContent.ShopId,
                [new(null, [SnorkelingContent.UpgradeTicket, SnorkelingContent.ChanceTicket(Phase), Phase == 1 ? 490002428 : 490002430])]));

        public ValueTask<NpcShopDefinition?> GetShopVariantAsync(int npcId, int shopId, CancellationToken ct) => GetShopAsync(npcId, ct);

        public ValueTask<NpcShopItemDefinition?> GetItemAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<NpcShopItemDefinition?>(SnorkelingContent.IsChanceTicket(itemId)
                ? new(itemId, null, 0, [new(SnorkelingContent.Coral(Phase), SnorkelingContent.ChanceTicketPrice)],
                    new(NpcShopLimitScope.Account, 1, true), 0, false, true)
                : new(itemId, null, 0, [new(SnorkelingContent.Coral(Phase), 4)], null, 0, false, true));

        ValueTask<DungeonDefinition?> IDungeonDefinitionSource.GetAsync(int dungeonId, CancellationToken ct) =>
            ValueTask.FromResult<DungeonDefinition?>(new(dungeonId, "fixture.dgn", 1, true, [])
            {
                RecommendedLevels = [85, 86],
            });

        ValueTask<ItemPlacement?> IItemPlacementDefinitionSource.GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<ItemPlacement?>(itemId == SnorkelingContent.MilestoneItem && !MilestoneAvailable ? null
                : new(2, 1000, new(BusinessInventorySpace.Consumable, 0, 47)));
    }

    private sealed class SnorkelingPvfTheory : TheoryAttribute
    {
        public const string DirectoryVariable = "A21_SNORKELING_PVF_DIR";
        public SnorkelingPvfTheory()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DirectoryVariable)))
                Skip = $"Set {DirectoryVariable} to the directory containing the three generated phase archives.";
        }
    }
}
