using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.GrowthEquipment;
using Dfo.Server.Protocol.Game.ReturnToSelection;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class GrowthEquipmentPlayTests
{
    [PvfFact]
    public async Task Registered_weapon_becomes_permanent_before_it_accepts_the_reinforcement_coupon()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(
            realArchive: new PvfContentOptions().ResolveArchivePath()!,
            configureServices: services =>
            {
                ManagedEventBaselineHost.RegisterIsolatedSelection(services);
                services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>();
                services.AddSessionEntryParticipant<GrowthEquipmentLoginParticipant>();
                services.AddSingleton<IGuildEconomySource, NoGuildEconomy>();
            });
        await server.SeedPlayerAsync();
        await server.SeedGrowthEquipmentRoleAsync();

        const int eventId = 2105;
        var ends = server.Now.AddDays(3);
        await server.SelectCharacterAsync();
        Assert.DoesNotContain(server.SelectedFrames, frame => IsFrame(frame, 0, 0x03E3));
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false);
        using (var response = await server.ChangeAsGmAsync(new(eventId, 0, "configure",
            "灵跃武器活动", "灵跃", "", "", "", server.Now.AddHours(-1), ends,
            JsonSerializer.SerializeToElement(new { pointsPerClear = 40 }))))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        using (var response = await server.ChangeAsGmAsync(new(eventId, 1, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        Assert.Contains(server.SelectedMessages.OfType<Dfo.Server.Protocol.Game.ManagedEvents.EventInformationMessage>(),
            message => message.Information.Any(info => info.EventId == eventId));
        using (var response = await server.ChangeAsGmAsync(new(eventId, 2, "disable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        Assert.Contains(server.SelectedMessages.OfType<Dfo.Server.Protocol.Game.ManagedEvents.EventInformationMessage>(),
            message => message.Information.All(info => info.EventId != eventId));
        AssertState(server.SelectedFrames, 0, 0, 0);
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false);
        using (var response = await server.ChangeAsGmAsync(new(eventId, 3, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        Assert.Contains(server.SelectedMessages.OfType<Dfo.Server.Protocol.Game.ManagedEvents.EventInformationMessage>(),
            message => message.Information.Any(info => info.EventId == eventId));

        var claim = await server.DispatchGrowthEquipmentAsync(0);
        AssertAction(claim, true, stage: 1);
        Assert.DoesNotContain(claim, frame => IsFrame(frame, 0, 0x000E));
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false, stage: 1);
        var box = await server.ReceiveGrowthBoxAsync(ends);
        await server.SwitchGrowthEquipmentCharacterAsync(rosterIndex: 1, characterId: 47);
        await Assert.ThrowsAsync<OpeningRejectedException>(() => server.PrepareGrowthBoxAsync(ends));
        await server.SwitchGrowthEquipmentCharacterAsync();
        var refusedChoice = await server.OpenGrowthBoxAsync(box, 100330507);
        Assert.DoesNotContain(refusedChoice, frame => IsFrame(frame, 0, 0x03E3));
        Assert.Contains(refusedChoice, frame => IsFrame(frame, 1, 0x00A0));
        Assert.Equal(0, await server.DrainGrowthProgressAsync());
        var opened = await server.OpenGrowthBoxAsync(box, 100330503);
        Assert.Contains(opened, frame => IsFrame(frame, 1, 0x00A0));
        Assert.DoesNotContain(opened, frame => IsFrame(frame, 0, 0x03E3));
        Assert.Equal(1, await server.DrainGrowthProgressAsync());
        AssertState(server.SelectedFrames, 3, 1, 0);
        var starter = await server.GrowthWeaponAsync();
        Assert.Equal(100330503, starter.ItemId);
        Assert.Equal(ends.ToUnixTimeSeconds(), starter.Lifetime.Deadline);
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false, stage: 3, points: 1);
        AssertAction(await server.DispatchGrowthEquipmentAsync(1), false, stage: 3, points: 1);
        AssertAction(await server.DispatchGrowthEquipmentAsync(77), false, stage: 3, points: 1);

        await server.SwitchGrowthEquipmentCharacterAsync();
        AssertGrowthEquipmentEntryOrder(server.SelectedFrames, registered: true);
        AssertState(server.SelectedFrames, 3, 1, 0);
        server.Now = server.Now.AddDays(1);
        await server.SwitchGrowthEquipmentCharacterAsync(rosterIndex: 1, characterId: 47);
        AssertGrowthEquipmentEntryOrder(server.SelectedFrames, registered: false);
        AssertState(server.SelectedFrames, 1, 0, 0);
        Assert.DoesNotContain(await server.TownReturnAsync(), line => line.Contains(" 0:03E3 ", StringComparison.Ordinal));
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false, stage: 1);
        await server.SeedGrowthLevelAsync(85);
        Assert.Empty(await server.ChangeGrowthLevelAsync(86));
        AssertState(await server.DispatchGrowthEquipmentAsync(1), 1, 0, 0);
        await server.SwitchGrowthEquipmentCharacterAsync();
        AssertGrowthEquipmentEntryOrder(server.SelectedFrames, registered: true);
        AssertState(server.SelectedFrames, 3, 2, 0);
        Assert.Single(await server.TownReturnAsync(), line => line.Contains(" 0:03E3 ", StringComparison.Ordinal));
        await server.ReconnectGrowthEquipmentAsync();
        AssertState(server.SelectedFrames, 3, 2, 0);
        await server.SeedGrowthLevelAsync(85);
        Assert.Empty(await server.ChangeGrowthLevelAsync(84));
        AssertState(await server.ChangeGrowthLevelAsync(86), 3, 22, 0);

        Assert.DoesNotContain(await server.SettleGrowthClearAsync(), frame => IsFrame(frame, 0, 0x03E3));
        await server.MoveGrowthWeaponAsync(wear: true);
        Assert.DoesNotContain(await server.SettleGrowthClearAsync(consumesFatigue: false), frame => IsFrame(frame, 0, 0x03E3));
        for (var clear = 1; clear <= 5; clear++)
            AssertState(await server.SettleGrowthClearAsync(repeatResult: clear == 1), 3, Math.Min(200, 22 + clear * 40), clear);
        var durationClaim = await server.DispatchGrowthEquipmentAsync(2);
        AssertAction(durationClaim, true, 3, 0, 5);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(
            Assert.Single(durationClaim, frame => IsFrame(frame, 0, 0x03E3)).AsSpan(19)));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(
            Assert.Single(durationClaim, frame => IsFrame(frame, 0, 0x03E3)).AsSpan(23)));
        Assert.DoesNotContain(durationClaim, frame => IsFrame(frame, 0, 0x000E));
        AssertAction(await server.DispatchGrowthEquipmentAsync(2), false, 3, 0, 5);
        var durationCoupon = await server.ReceiveGrowthRewardAsync(GrowthEquipmentRuleService.PermanentCoupon, ends, sequence: 42);

        await server.MoveGrowthWeaponAsync(wear: false);
        var (weaponSlot, unchanged) = await server.CarriedGrowthWeaponAsync();
        Assert.Equal(starter, unchanged);
        var upgraded = await server.UseGrowthCouponAsync(durationCoupon, weaponSlot, permanent: true);
        Assert.Equal(1, Assert.Single(upgraded, frame => IsFrame(frame, 1, 0x0204))[15]);
        Assert.Equal(3, upgraded.Count(frame => IsFrame(frame, 0, 0x000E)));
        Assert.Equal(0, Assert.Single(await server.UseGrowthCouponAsync(durationCoupon, weaponSlot, permanent: true),
            frame => IsFrame(frame, 1, 0x0204))[15]);
        var permanent = await server.GrowthWeaponAsync();
        Assert.Equal(100330539, permanent.ItemId);
        Assert.Equal(starter.ItemUid, permanent.ItemUid);
        Assert.Equal(starter.InstanceValue, permanent.InstanceValue);
        Assert.Equal(starter.ReinforcementLevel, permanent.ReinforcementLevel);
        Assert.True(permanent.Lifetime.IsPermanent);

        server.Now = server.Now.AddDays(1);
        await server.MoveGrowthWeaponAsync(wear: true);
        AssertState(await server.SettleGrowthClearAsync(), 3, 40, 1);
        var reinforcementClaim = await server.DispatchGrowthEquipmentAsync(1);
        AssertAction(reinforcementClaim, true, 3, 35, 1);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(
            Assert.Single(reinforcementClaim, frame => IsFrame(frame, 0, 0x03E3)).AsSpan(19)));
        Assert.DoesNotContain(reinforcementClaim, frame => IsFrame(frame, 0, 0x000E));
        AssertAction(await server.DispatchGrowthEquipmentAsync(1), false, 3, 35, 1);
        var reinforcementCoupon = await server.ReceiveGrowthRewardAsync(GrowthEquipmentRuleService.ReinforcementCoupon, ends, sequence: 43);
        await server.MoveGrowthWeaponAsync(wear: false);
        var (permanentSlot, _) = await server.CarriedGrowthWeaponAsync();
        Assert.Equal(0, Assert.Single(await server.UseGrowthCouponAsync(reinforcementCoupon, (short)(permanentSlot + 1), permanent: false),
            frame => IsFrame(frame, 1, 0x0050))[15]);
        Assert.Equal(1, Assert.Single(await server.UseGrowthCouponAsync(reinforcementCoupon, permanentSlot, permanent: false),
            frame => IsFrame(frame, 1, 0x0050))[15]);
        Assert.Equal(0, Assert.Single(await server.UseGrowthCouponAsync(reinforcementCoupon, permanentSlot, permanent: false),
            frame => IsFrame(frame, 1, 0x0050))[15]);
        Assert.Equal(11, (await server.GrowthWeaponAsync()).ReinforcementLevel);

        await server.ReconnectGrowthEquipmentAsync();
        AssertState(server.SelectedFrames, 3, 35, 1);
        Assert.Equal(permanent.ItemUid, (await server.GrowthWeaponAsync()).ItemUid);
        Assert.Equal(11, (await server.GrowthWeaponAsync()).ReinforcementLevel);
        server.Now = ends;
        AssertAction(await server.DispatchGrowthEquipmentAsync(0), false);
        Assert.True((await server.GrowthWeaponAsync()).Lifetime.IsPermanent);
    }

    private static bool IsFrame(byte[] frame, byte selector, ushort type) =>
        frame[0] == selector && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

    private static void AssertGrowthEquipmentEntryOrder(IReadOnlyList<byte[]> frames, bool registered)
    {
        var packets = frames.ToArray();
        var acknowledgement = Array.FindIndex(packets, frame => IsFrame(frame, 1, 0x0004));
        var information = Array.FindIndex(packets, frame => IsFrame(frame, 0, 0x006C));
        var state = Array.FindIndex(packets, frame => IsFrame(frame, 0, 0x03E3));
        Assert.True(acknowledgement >= 0 && information >= 0 && state > acknowledgement && state > information);
        Assert.Equal(registered, information < acknowledgement);
        var lists = packets.Where(frame => IsFrame(frame, 0, 0x006C)).ToArray();
        Assert.Equal(registered ? 2 : 1, lists.Length);
        if (registered) Assert.Equal(lists[0][15..], lists[1][15..]);
    }

    private static void AssertAction(IReadOnlyList<byte[]> frames, bool success, int stage = 0, int points = 0, int clears = 0)
    {
        var ack = Assert.Single(frames, frame => IsFrame(frame, 1, 0x03E1));
        Assert.Equal(success ? new byte[] { 1 } : new byte[] { 0, 0 }, ack[15..]);
        AssertState(frames, stage, points, clears);
    }

    private static void AssertState(IReadOnlyList<byte[]> frames, int stage, int points, int clears)
    {
        var state = Assert.Single(frames, frame => IsFrame(frame, 0, 0x03E3));
        Assert.Equal(39, state.Length);
        Assert.Equal(stage, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(15)));
        Assert.Equal(points, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(27)));
        Assert.Equal(clears, BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(31)));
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

}

public sealed class GrowthEquipmentArchiveTests
{
    [PvfFact]
    public async Task Active_A21_archive_resolves_the_selection_box_and_its_weapon_pairs()
    {
        using var host = ProductionComposition.Build();
        Assert.True(await host.Provider.GetRequiredService<GrowthEquipmentRuleService>().HasRewardContentAsync(default));
    }

    [PvfFact]
    public async Task First_claim_mails_a_real_pvf_box_even_while_busy_and_limits_the_whole_account()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(
            realArchive: new PvfContentOptions().ResolveArchivePath()!,
            configureServices: services =>
            {
                ManagedEventBaselineHost.RegisterIsolatedSelection(services);
                services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>();
                services.AddSingleton<ICharacterActivityQuery, BusyGrowthCharacter>();
            });
        await server.SeedPlayerAsync();
        await server.SeedGrowthEquipmentMailTestCharactersAsync();
        var endsAt = server.Now.AddDays(3);
        using (var response = await server.ChangeAsGmAsync(new(2105, 0, "configure",
            "灵跃武器活动", "灵跃", "", "", "", server.Now.AddHours(-1), endsAt)))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        using (var response = await server.ChangeAsGmAsync(new(2105, 1, "enable")))
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        await server.SelectCharacterAsync();
        server.LeaveTownForGrowthEquipmentClaim();

        var first = await server.DispatchGrowthEquipmentAsync(0);
        Assert.Equal(1, ClaimAcknowledgement(first));
        var repeated = await server.DispatchGrowthEquipmentAsync(0);
        Assert.Equal(0, ClaimAcknowledgement(repeated));
        await server.ReceiveGrowthBoxAsync(endsAt);

        await server.ReconnectGrowthEquipmentAsync(rosterIndex: 1, characterId: 47);
        Assert.Equal(0, ClaimAcknowledgement(await server.DispatchGrowthEquipmentAsync(0)));
        Assert.Empty(await server.ReadInboxAsync());
    }

    private static byte ClaimAcknowledgement(IReadOnlyList<byte[]> frames) =>
        Assert.Single(frames, frame => frame[0] == 1
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x03E1)[15];

    private sealed class BusyGrowthCharacter : ICharacterActivityQuery
    {
        public CharacterActivity Of(SelectedSessionIdentity session) => CharacterActivity.OrdinaryDungeon;
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private ushort growthBoxSequence = 3;

    internal Task SeedGrowthEquipmentRoleAsync() => host.ExecuteAsync("""
        UPDATE characters SET job=0,grow_type=0 WHERE character_id=1;
        UPDATE characters SET name_bytes=X'416C74' WHERE character_id=47;
        """);

    internal Task SeedGrowthEquipmentMailTestCharactersAsync() => host.ExecuteAsync("""
        UPDATE characters SET level=1, exp=0 WHERE character_id=1;
        UPDATE characters SET name_bytes=X'416C74' WHERE character_id=47;
        """);

    internal void LeaveTownForGrowthEquipmentClaim() => TestGameplay.Run(Services, () =>
    {
        var runtime = Get<IOnlineCharacterRuntimeDomainService>();
        Assert.NotNull(runtime.LeaveTown(Session, TownAreaDepartureReason.DungeonEntry));
        Assert.Null(runtime.StandingOf(Session));
    });

    internal async Task ReconnectGrowthEquipmentAsync(ushort rosterIndex = 0, int characterId = 1)
    {
        GmTestPlayers.Cleanup(host, Session);
        session = null;
        outbound.Clear();
        await SelectRosterCharacterAsync(rosterIndex, characterId);
    }

    internal async Task SwitchGrowthEquipmentCharacterAsync(ushort rosterIndex = 0, int characterId = 1)
    {
        var previous = Session;
        Assert.True(await Get<ICommandBus>().SendAsync(new GameReturnToSelectionCommand(new(Connection),
            new(new(1, 0x0007, 0, growthBoxSequence++)))));
        outbound.Clear();
        Assert.True(await Get<ICommandBus>().SendAsync(new GameSelectCharacterCommand(new(Connection),
            new(new(1, 0x0004, 0, growthBoxSequence++), rosterIndex))));
        Assert.True(Get<ISelectedSessionDomainService>().TryGetInWorld(new CharacterId(characterId), out var selected));
        Assert.Equal(previous.ConnectionId, selected.ConnectionId);
        Assert.NotEqual(previous, selected);
        session = selected;
    }

    internal Task<GrowthEquipmentBoxOpening> PrepareGrowthBoxAsync(DateTimeOffset expires) => WriteAsync(() =>
        Get<IGrowthEquipmentDomainService>().PrepareBoxOpeningAsync(Session,
            ItemLifetime.At(checked((int)expires.ToUnixTimeSeconds())), Now, default));

    internal async Task<IReadOnlyList<byte[]>> DispatchGrowthEquipmentAsync(int action)
    {
        outbound.Clear();
        const ushort type = 0x03E1;
        var decoder = Get<IEnumerable<GameMessageDecoderRegistration>>().Single(registration =>
            registration.Selector == 1 && registration.Type == type);
        // The retail client copies fourteen opaque bytes before the action. No reserved value is assumed.
        var body = Enumerable.Repeat((byte)0xAB, 18).ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), action);
        var message = ((IGameMessageDecoder)Services.GetRequiredService(decoder.DecoderType))
            .Decode(new(1, type, 0, 1), body)!;
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        return SelectedFrames;
    }

    internal Task SeedGrowthLevelAsync(byte level)
    {
        var experience = Get<IExperienceRuleService>().CharacterScale().ExperienceForLevel(level);
        return host.ExecuteAsync($"UPDATE characters SET level={level},exp={experience} WHERE character_id={Session.CharacterId.Value}");
    }

    internal async Task<IReadOnlyList<byte[]>> ChangeGrowthLevelAsync(byte level)
    {
        outbound.Clear();
        var changed = await WriteAsync(() => Get<ICharacterDomainService>().Get(Session.CharacterId).SetLevelAsync(level, default));
        Assert.Equal(level, changed.Level);
        var dispatcher = Get<DomainEventDispatcher>();
        Assert.Equal(1, await dispatcher.DrainOnceAsync("growth-equipment.level"));
        await dispatcher.DrainOnceAsync("growth-equipment.score-notification");
        return SelectedFrames;
    }

    internal ValueTask<int> DrainGrowthProgressAsync() =>
        Get<DomainEventDispatcher>().DrainOnceAsync("growth-equipment.score-notification");

    internal async Task<IReadOnlyList<byte[]>> SettleGrowthClearAsync(bool consumesFatigue = true, bool repeatResult = false)
    {
        var run = (await PrepareSettlingRunAsync(dungeonId: 2008, consumesFatigue: consumesFatigue)).RunId;
        await SendPreparedClearResultAsync();
        var frames = SelectedFrames;
        if (repeatResult)
        {
            outbound.Clear();
            var request = new SetPlayResultRequest(new(1, 0x002E, 0, 2), ClientRankPoint: 80);
            await Get<ICommandBus>().SendAsync(new GameSetPlayResultCommand(new(Connection), request));
            Assert.DoesNotContain(SelectedFrames, frame => frame[0] == 0
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x03E3);
        }
        Assert.True(await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, run)));
        return frames;
    }

    internal Task<ItemSnapshot> GrowthWeaponAsync() => WriteAsync(async () =>
        Assert.Single(await GrowthContainer(BusinessInventorySpace.CarriedEquipment).GetAllAsync(default)).Snapshot);

    internal Task<(short Slot, ItemSnapshot Item)> CarriedGrowthWeaponAsync() => WriteAsync(async () =>
    {
        var item = Assert.Single(await GrowthContainer(BusinessInventorySpace.CarriedEquipment).GetAllAsync(default));
        var slot = A21InventoryLayout.ToGameSlot(new BusinessSlot(BusinessInventorySpace.CarriedEquipment, item.SlotIndex));
        return (checked((short)slot.Index), item.Snapshot);
    });

    internal async Task<short> ReceiveGrowthRewardAsync(int itemId, DateTimeOffset endsAt, ushort sequence)
    {
        var attachments = (await ReadInboxAsync()).SelectMany(mail => mail.Attachments);
        var attachment = Assert.Single(attachments, attachment =>
            attachment.Asset is MailAsset.Stackable asset && asset.ItemId == itemId);
        Assert.Equal(1, Assert.IsType<MailAsset.Stackable>(attachment.Asset).Count);
        var assets = await ClaimMailboxAttachmentAsync(attachment.Id, sequence);
        var item = Assert.Single(assets.Updates);
        Assert.Equal(endsAt.ToUnixTimeSeconds(), item.Core.ExpireTime);
        return checked((short)A21InventoryLayout.ToGameSlot(item.Slot).Index);
    }

    internal async Task<IReadOnlyList<byte[]>> UseGrowthCouponAsync(short source, short target, bool permanent)
    {
        outbound.Clear();
        var type = permanent ? (ushort)0x0204 : (ushort)0x0050;
        var body = new byte[permanent ? 19 : 16];
        if (permanent)
        {
            BinaryPrimitives.WriteInt16LittleEndian(body, source);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), 0x58);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(15), target);
        }
        else
        {
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), target);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 100330539);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(8), source);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(10), -1);
        }
        var decoder = Get<IEnumerable<GameMessageDecoderRegistration>>().Single(registration =>
            registration.Selector == 1 && registration.Type == type);
        var sequence = growthBoxSequence++;
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
        {
            InboundOrdinal = sequence,
            SequenceIsFresh = true,
        }.WithRawBody(body);
        var message = ((IGameMessageDecoder)Services.GetRequiredService(decoder.DecoderType)).Decode(metadata, body)!;
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        return SelectedFrames;
    }

    internal async Task<short> ReceiveGrowthBoxAsync(DateTimeOffset endsAt)
    {
        var mail = Assert.Single(await ReadInboxAsync());
        Assert.Equal(0, mail.SenderCharacterId);
        Assert.Equal(endsAt, mail.ExpiresAt);
        var attachment = Assert.Single(mail.Attachments);
        var gift = Assert.IsType<MailAsset.Stackable>(attachment.Asset);
        Assert.Equal(GrowthEquipmentRuleService.WeaponBox, gift.ItemId);
        Assert.Equal(1, gift.Count);
        var assets = await ClaimMailboxAttachmentAsync(attachment.Id, sequence: 2);
        var box = Assert.Single(assets.Updates);
        Assert.Equal(endsAt.ToUnixTimeSeconds(), box.Core.ExpireTime);
        return checked((short)A21InventoryLayout.ToGameSlot(box.Slot).Index);
    }

    internal async Task<IReadOnlyList<byte[]>> OpenGrowthBoxAsync(short slot, int selection)
    {
        outbound.Clear();
        const ushort type = 0x00A0;
        var decoder = Get<IEnumerable<GameMessageDecoderRegistration>>().Single(registration =>
            registration.Selector == 1 && registration.Type == type);
        var body = new byte[9];
        BinaryPrimitives.WriteInt16LittleEndian(body, slot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), selection);
        var sequence = growthBoxSequence++;
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
        {
            InboundOrdinal = sequence,
            SequenceIsFresh = true,
        }.WithRawBody(body);
        var message = ((IGameMessageDecoder)Services.GetRequiredService(decoder.DecoderType))
            .Decode(metadata, body)!;
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        return SelectedFrames;
    }

    internal Task MoveGrowthWeaponAsync(bool wear) => WriteAsync(async () =>
    {
        var source = GrowthContainer(wear ? BusinessInventorySpace.CarriedEquipment : BusinessInventorySpace.WornEquipment);
        var target = GrowthContainer(wear ? BusinessInventorySpace.WornEquipment : BusinessInventorySpace.CarriedEquipment);
        var item = Assert.Single(await source.GetAllAsync(default));
        var moved = await source.TakeAsync(item, null, default);
        await target.PutAsync(0, moved, default);
        await source.FlushAsync(default);
        await target.FlushAsync(default);
        return true;
    });

    private IBusinessItemContainer GrowthContainer(BusinessInventorySpace space) =>
        Get<ICharacterBusinessInventoryDomainService>().GetStore(Session.CharacterId, BusinessInventoryStoreKind.Item)
            .GetContainer(space, isDefault: space == BusinessInventorySpace.CarriedEquipment);
}
