using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class FishingNativeWireTests
{
    [PvfFact]
    public async Task Native_bait_and_pond_use_account_progress_and_committed_inventory()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new FishingClock();
        var fits = true;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?> { ["Fishing:EnableNative"] = "true" },
            Decorate = services => services.Decorate<IItemDeliveryDomainService>(
                (_, inner) => new InventoryCapacity(inner, () => fits)),
        }, ct);
        var management = server.Services.GetRequiredService<IEventManagementDomainService>();
        var changes = server.Services.GetRequiredService<IEventService>();
        var fishing = server.Services.GetRequiredService<IFishingDomainService>();
        var online = server.Services.GetRequiredService<ISelectedSessionSnapshotQuery>();
        long revision = 0;
        const int plainBait = 490003446;
        const int canItem = 490003474;
        const int eventId = 60095;
        await ChangeAsync(new(eventId, revision, "configure", "Fishing", "Fishing", "", "", "", clock.Now.AddDays(-1), clock.Now.AddDays(3)));
        await ChangeAsync(new(eventId, revision, "enable"));

        using var player = await server.EnterWorldAsync("native-fish", "native-fish", "FishNative", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=30,exp=50000000,tutorial_completed=1;", ct));
        await player.FenceAsync(ct);
        Assert.Contains(player.Frames, f => f.Is(0, 0x048A) && f.Body.SequenceEqual(new byte[6]));
        Assert.Equal(1, await CountAsync(plainBait));
        Assert.Equal(1, await CountAsync(490003447));
        Assert.Equal(1, await CountAsync(490003448));
        var session = Assert.Single(online.Snapshot());

        async Task<bool> SampleAsync(int seconds)
        {
            clock.Now = clock.Now.AddSeconds(seconds);
            var signal = false;
            await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
                signal = await fishing.SampleOnlineAsync(session, clock.Now, ct)));
            return signal;
        }

        async Task<byte[]> ClaimAsync(int size = 18)
        {
            await player.SendAsync(0x04B0, new byte[size], ct);
            return (await player.ReadUntilAsync(f => f.Is(1, 0x04B0), ct)).Body.ToArray();
        }

        var early = await ClaimAsync();
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, early);
        Assert.Equal(new byte[] { 0, 0x11 }, await ClaimAsync(17));
        Assert.False(await SampleAsync(60)); // Not continuous; never credit the unattended interval.
        for (var i = 0; i < 29; i++) Assert.False(await SampleAsync(30));
        clock.Now = clock.Now.AddSeconds(30);
        const string task = "fishing.online";
        var state = new ScheduledTaskRunState { Requested = clock.Now };
        await server.Services.GetRequiredService<ICommandBus>().SendInternalAsync(
            new ScheduledGameplayTaskCommand(task, state, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                $"timer:ScheduledTaskHostedService/{task}", InternalCommandCancellation.BodyOnly), ct);
        var ready = await player.ReadUntilAsync(f => f.Is(0, 0x048A) && f.Body[0] == 1, ct);
        Assert.Equal((uint)900, BinaryPrimitives.ReadUInt32LittleEndian(ready.Body[1..]));
        Assert.Equal((byte)0, ready.Body[5]);
        fits = false;
        Assert.Equal(new byte[] { 0, 0x11 }, await ClaimAsync());
        Assert.Equal(1, await CountAsync(plainBait));
        fits = true;
        var claimed = await ClaimAsync();
        Assert.Equal((byte)1, claimed[0]);
        Assert.Equal((byte)1, claimed[10]);
        Assert.Equal(16, await CountAsync(plainBait));
        Assert.Equal(claimed, await ClaimAsync());
        Assert.Equal(16, await CountAsync(plainBait));

        var slotRow = Assert.Single(await server.QueryAsync($"SELECT slot_index FROM item_slots WHERE owner_id=1 AND id={plainBait};", ct));
        var baitSlot = checked((ushort)Convert.ToInt32(slotRow[0]));
        var body = new byte[3];
        BinaryPrimitives.WriteUInt16LittleEndian(body, baitSlot);
        await MoveAsync(0);
        Assert.Equal(new byte[] { 0, 0x11 }, await CastAsync(body));
        await MoveAsync(2);
        Assert.Equal(new byte[] { 0, 0x11 }, await CastAsync(body[..2])); // Older letter sharing the opcode.
        body[2] = 2;
        Assert.Equal(new byte[] { 0, 0x11 }, await CastAsync(body));
        body[2] = 0;
        var manual = await CastAsync(body);
        AssertCatch(manual, 1);
        var frameSequence = player.LastOutboundSequence;
        body[2] = 1;
        Assert.Equal(new byte[] { 0, 0x11 }, await CastAsync(body)); // Cadence is server owned.
        clock.Now = clock.Now.AddSeconds(3);
        await player.SendAsync(0x01B2, body, ct, replaySequence: frameSequence);
        await player.FenceAsync(ct);
        Assert.Equal(1, await CountAsync(canItem));
        AssertCatch(await CastAsync(body), 2);
        Assert.Equal(14, await CountAsync(plainBait));
        Assert.Equal(2, await CountAsync(canItem));

        clock.Now = clock.Now.AddSeconds(3);
        fits = false;
        Assert.Equal(new byte[] { 0, 0x11 }, await CastAsync(body));
        Assert.Equal(14, await CountAsync(plainBait));
        Assert.Equal(2, await CountAsync(canItem));
        fits = true;
        await SampleAsync(24);
        for (var i = 0; i < 29; i++) await SampleAsync(30);
        Assert.Equal((byte)2, (await ClaimAsync())[10]);
        Assert.Equal(11, await CountAsync(490003447));
        for (var i = 0; i < 60; i++) await SampleAsync(30);
        Assert.Equal((byte)255, (await ClaimAsync())[10]);
        Assert.Equal(6, await CountAsync(490003448));

        var (mid, ticket) = await server.IssueTicketAsync("native-fish", ct);
        using var again = await server.ConnectAsync("native-fish-again", ct);
        await again.LoginAsync(mid, ticket, ct);
        await again.SelectCharacterAsync(ct);
        await again.FenceAsync(ct);
        Assert.Contains(again.Frames, f => f.Is(0, 0x048A) && f.Body[5] == byte.MaxValue);
        Assert.Equal(14, await CountAsync(plainBait));
        Assert.Equal(2, await CountAsync(canItem));

        var character = server.Services.GetRequiredService<ICharacterDomainService>().Get(session.CharacterId);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            _ = await character.AddGoldAsync(5000, ct)));
        var purchase = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(purchase, plainBait);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(8), 101215);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(12), 20204);
        await MoveAsync(0, again);
        Assert.Equal((byte)0, await BuyAsync());
        await MoveAsync(2, again);
        Assert.Equal((byte)1, await BuyAsync());
        Assert.Equal(15, await CountAsync(plainBait));
        await ChangeAsync(new(eventId, revision, "disable"));
        Assert.Equal((byte)0, await BuyAsync());
        Assert.Equal(15, await CountAsync(plainBait));

        async Task<byte> BuyAsync()
        {
            await again.SendAsync(0x0015, purchase, ct);
            return (await again.ReadUntilAsync(f => f.Is(1, 0x0015), ct)).Body[0];
        }

        async Task<byte[]> CastAsync(byte[] payload)
        {
            await player.SendAsync(0x01B2, payload, ct);
            var frame = await player.ReadUntilAsync(f => f.Is(1, 0x01B2), ct);
            await player.FenceAsync(ct);
            return frame.Body.ToArray();
        }

        void AssertCatch(byte[] packet, int cans)
        {
            Assert.Equal((byte)1, packet[0]);
            Assert.Equal(plainBait, BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(1)));
            Assert.InRange(packet[5], 1, 2);
            Assert.Equal(6 + packet[5] * 12, packet.Length);
            Assert.Equal(canItem, BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(8)));
            Assert.Equal(cans, BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(12)));
        }

        async Task<int> CountAsync(int item) => Convert.ToInt32(Assert.Single(await server.QueryAsync(
            $"SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id={item};", ct))[0]);

        async Task MoveAsync(byte area, WireClient? client = null)
        {
            var map = new byte[15];
            map[0] = 2;
            map[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(map.AsSpan(2), 2000);
            BinaryPrimitives.WriteInt16LittleEndian(map.AsSpan(4), 240);
            var actor = client ?? player;
            await actor.SendAsync(0x0024, map, ct);
            await actor.FenceAsync(ct);
        }

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var result = await management.ChangeAsync(change, "fishing-native-test", clock.Now, ct);
            revision = result.Entries.Single(entry => entry.EventId == eventId).Revision;
            await changes.EnqueueAsync(new ManagedEventConfigurationChanged(eventId, revision), ct);
        }));
    }

    private sealed class InventoryCapacity(IItemDeliveryDomainService inner, Func<bool> fits) : IItemDeliveryDomainService
    {
        public ValueTask<long> PendingQuantityAsync(CharacterId character, int itemId, CancellationToken ct) =>
            inner.PendingQuantityAsync(character, itemId, ct);

        public ValueTask<ItemDeliveryReceipt> GrantToInventoryAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct, bool mailOverflow,
            ItemDeliveryOptions? options = null)
        {
            if (!fits() && source == "钓鱼")
                throw new ContainerAdditionException(ContainerAdditionFailure.NoRoom);
            return inner.GrantToInventoryAsync(account, character, grants, source, ct, mailOverflow, options);
        }

        public ValueTask<ItemDeliveryReceipt> GrantByMailAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string subject, CancellationToken ct, ItemDeliveryOptions? options = null) =>
            inner.GrantByMailAsync(account, character, grants, subject, ct, options);
    }

    private sealed class FishingClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}