using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Networking;
using Dfo.Server.Testing;
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests;

public sealed class HalloweenTrainHostTests
{
    private const int Ticket = 490003246;
    private const int Candy = 490003247;
    private const int Port = 21929;

    [PvfFact]
    [Trait("Category", "Integration")]
    public async Task Directed_entry_load_native_result_and_return_charge_and_deliver_once()
    {
        var clock = new TrainClock();
        RecordedOutbound? frames = null;
        await using var host = await GmTestHost.StartAsync(realContent: true, clock: clock,
            configuration: new Dictionary<string, string?>
            {
                ["Logging:LogLevel:Dfo.Server.Protocol.Game.DungeonEntry"] = "Debug",
                ["Channel:Channels:0:Id"] = "11",
                ["Channel:Channels:0:Name"] = "Town",
                ["Channel:Channels:0:Port"] = Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }, configureServices: services => frames = RecordedOutbound.AddTo(services));
        await host.ExecuteAsync("""

            INSERT INTO accounts(account_id, m_id, password_hash) VALUES (1, 'player01', 'placeholder');
            INSERT INTO characters(character_id, account_id, name, name_bytes, job, grow_type, level, town_id, area_id, pos_x, pos_y)
                VALUES (1, 1, 'TrainTest', X'547261696E54657374', 1, 2, 86, 3, 4, 100, 200);
            INSERT INTO character_condition(character_id, pc_room_state) VALUES (1, 0);
            INSERT INTO character_stats(character_id) VALUES (1);
            INSERT INTO character_settings(character_id) VALUES (1);
            INSERT INTO character_pvp_record(character_id) VALUES (1);
            """);
        var user = await GmTestPlayers.ConnectAsync(host, 1, Port);
        var session = GmTestPlayers.Publish(host, user, 1, 1, Port);
        var services = host.Services;
        var dispatcher = services.GetRequiredService<INetworkMessageDispatcher>();
        var decoders = services.GetServices<GameMessageDecoderRegistration>().ToArray();
        var runs = services.GetRequiredService<IDungeonRunQueryDomainService>();
        await TestGameplay.RunAsync(services, async () =>
        {
            var view = await services.GetRequiredService<ISelectedCharacterCurrentViewDomainService>().TryLoadAsync(session, default);
            Assert.NotNull(view);
            await services.GetRequiredService<ISelectCharacterEntryInventoryDomainService>().PrepareLeaseAsync(session, view, default);
        });
        var eventManagement = services.GetRequiredService<IEventManagementDomainService>();
        var mailbox = TestUseCase.Mailbox(services);
        var startFatigue = await services.GetRequiredService<ICharacterFatigueDomainService>().BalanceOfAsync(session.CharacterId, default);

        ushort sequence = 0;
        byte[] selection = [0x23, 0x10];
        byte[] entry = new byte[15];
        BinaryPrimitives.WriteUInt32LittleEndian(entry, 4131);
        entry[4] = 3; // A21's Pumpkin Express NPC sends this difficulty in CMD 0x0010.

        await Send(0x000F, selection);
        await Send(0x0010, entry);
        Assert.Null(runs.Find(session.CharacterId));
        await Send(0x002A, []);

        await Activity(new(2371, 0, "configure", "列车", "列车", "", "", "",
            clock.Now.AddHours(-1), clock.Now.AddHours(1)));
        await Activity(new(2371, 1, "enable"));
        Assert.Contains(await eventManagement.GetEventInfoListAsync(session.AccountId, clock.Now, default), e => e.EventId == 2371);

        await Send(0x000F, selection);
        await Send(0x0010, entry);
        Assert.Null(runs.Find(session.CharacterId));
        await Send(0x002A, []);

        var supply = await TestGameplay.RunAsync(services, async () =>
        {
            await mailbox.SendAsync(MailBuilder.FromSystem(session.CharacterId).WithText("Test", "").AddStackable(Ticket, 30).Build());
            return Assert.Single(await mailbox.InboxAsync(session.CharacterId));
        });
        await TestGameplay.RunAsync(services, () => mailbox.ClaimAsync(session.CharacterId, Assert.Single(supply.Attachments).Id).AsTask());
        Assert.Equal(30, await ItemCount(Ticket));

        await Send(0x000F, selection);
        await Send(0x0010, entry);
        var run = runs.Find(session.CharacterId);
        Assert.NotNull(run);
        Assert.Equal(DungeonRunKind.HalloweenTrain, run.Layout.Mode.Kind);
        Assert.Equal(25647, run.CurrentRoomMapId);
        Assert.Equal(20, await ItemCount(Ticket));
        await Send(0x0010, entry);
        Assert.Equal(20, await ItemCount(Ticket));

        Assert.Equal((byte)0, await Result(6, 1));
        await Send(0x0025, new byte[8]);
        Assert.Contains(session.CharacterId, runs.Find(session.CharacterId)!.ReadyParticipants);
        Assert.Equal((byte)0, await Result(6, 1));
        clock.Now = clock.Now.AddSeconds(10);
        Assert.Equal((byte)0, await Result(7, 1));
        Assert.Equal((byte)0, await Result(4, 1));
        await TestGameplay.RunAsync(services, async () =>
        {
            await using var transaction = services.GetRequiredService<DomainTransactionScope>().Begin();
            Assert.True(await services.GetRequiredService<IHalloweenTrainDomainService>().SettleAsync(
                session.CharacterId, 6, 3, clock.Now, default));
            // Disposing without a commit must release both the result reservation and the mail.
        });
        Assert.DoesNotContain(await mailbox.InboxAsync(session.CharacterId),
            mail => mail.DeliveryKey.StartsWith("halloween-train:", StringComparison.Ordinal));
        Assert.Equal((byte)1, await Result(6, 3));
        clock.Now = clock.Now.AddSeconds(2);
        Assert.Equal((byte)1, await Result(6, 3));
        Assert.Equal((byte)0, await Result(6, 4));
        Assert.False(runs.Find(session.CharacterId)!.ClearOpen);
        var beforeReturn = frames!.Frames.Count;
        clock.Now = clock.Now.AddSeconds(1);
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            while (!HasTownReturn() && !timeout.IsCancellationRequested)
                await Task.Delay(25);
        }
        Assert.Null(runs.Find(session.CharacterId));
        Assert.True(HasTownReturn(), "The return timer must send the town area notification.");
        Assert.Equal((byte)0, await Result(6, 3));
        await ClaimReward(23);

        await EnterAndLoad();
        clock.Now = clock.Now.AddSeconds(50);
        Assert.Equal((byte)1, await Result(3, 50));
        await Send(0x002A, []);
        await ClaimReward(16);

        await EnterAndLoad();
        clock.Now = clock.Now.AddSeconds(66);
        Assert.Equal((byte)0, await Result(3, 1));
        await Send(0x002A, []);
        Assert.Null(runs.Find(session.CharacterId));
        Assert.Equal((byte)0, await Result(6, 0));
        Assert.Equal(0, await ItemCount(Ticket));
        Assert.Equal(39, await ItemCount(Candy));

        const int shopReward = 490003251;
        var buy = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(buy, shopReward);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(8), 101209);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(12), 20191);
        await Send(0x0015, buy);
        Assert.Equal(24, await ItemCount(Candy));
        Assert.Equal(1, await ItemCount(shopReward));
        Assert.Equal(startFatigue, await services.GetRequiredService<ICharacterFatigueDomainService>().BalanceOfAsync(session.CharacterId, default));

        bool HasTownReturn() => frames!.Frames.Skip(beforeReturn).Any(frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == GameProtocol.UserAreaNotificationType);

        async Task Send(ushort type, byte[] body)
        {
            var registration = decoders.Single(registration => registration.Selector == 1 && registration.Type == type);
            var decoder = (IGameMessageDecoder)services.GetRequiredService(registration.DecoderType);
            var current = ++sequence;
            var metadata = new GameMessageMetadata(1, type, 0, current)
            {
                InboundOrdinal = current,
                SequenceIsFresh = true,
            };
            var request = decoder.Decode(metadata.WithRawBody(body), body);
            Assert.NotNull(request);
            await dispatcher.DispatchAsync(new(user.Connection), request, default);
        }

        async Task<byte> Result(uint sections, uint carts)
        {
            var body = new byte[22];
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), sections);
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(18), carts);
            var before = frames!.Frames.Count;
            await Send(0x04EB, body);
            var ack = Assert.Single(frames.Frames.Skip(before),
                frame => frame[0] == 1 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x04EB);
            Assert.Equal(ack[15] == 1 ? 16 : 17, ack.Length);
            return ack[15];
        }

        async Task EnterAndLoad()
        {
            await Send(0x000F, selection);
            await Send(0x0010, entry);
            await Send(0x0025, new byte[8]);
            Assert.Contains(session.CharacterId, runs.Find(session.CharacterId)!.ReadyParticipants);
        }

        async Task Activity(EventChange change) => await TestGameplay.RunAsync(services,
            () => TestUseCase.RunAsync(services, () => eventManagement.ChangeAsync(change, "test", clock.Now, default)));

        async Task<int> ItemCount(int item) =>
            int.Parse(Assert.Single(await host.ReadAsync($"SELECT COALESCE(SUM(count), 0) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id={item}")),
                System.Globalization.CultureInfo.InvariantCulture);

        async Task ClaimReward(int amount)
        {
            var reward = Assert.Single(await mailbox.InboxAsync(session.CharacterId),
                mail => mail.DeliveryKey.StartsWith("halloween-train:", StringComparison.Ordinal)
                    && mail.Attachments.Any(item => !item.Claimed));
            var attachment = Assert.Single(reward.Attachments);
            var asset = Assert.IsType<MailAsset.Stackable>(attachment.Asset);
            Assert.Equal((Candy, amount), (asset.ItemId, asset.Count));
            await TestGameplay.RunAsync(services, () => mailbox.ClaimAsync(session.CharacterId, attachment.Id).AsTask());
        }
    }

    private sealed class TrainClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
