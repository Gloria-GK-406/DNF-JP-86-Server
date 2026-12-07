using System.Buffers.Binary;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Dfo.Server.Application.Tests.Marriage.MarriageHarness;
using TravelWorld = Dfo.Server.Application.Tests.Marriage.MarriageHarness.World;

namespace Dfo.Server.Application.Tests.Marriage;

public sealed class MarriageTravelTests
{
    private const int TicketId = 10002915;
    private const int KeyId = 10002861;
    private static readonly CharacterPositionState Origin = new(2, 1, 100, 200, 0);
    private static readonly CharacterPositionState Destination = new(2, 2, 345, 210, 0);

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public async Task Native_confirmation_spends_only_the_ticket_and_commits_public_position_once(int keys)
    {
        await using var world = await MarriedAsync(keys);
        var f = world.F;
        var confirm = await LocateAsync(world);
        AssertAssets(world, 2, keys, Origin);

        // A step by the same spouse in the same area preserves the confirmation.
        Move(world, world.Peer, Destination with { X = 350 });
        await Task.WhenAll(Wire(world, 0x03FC, confirm, 8).AsTask(), Wire(world, 0x03FC, confirm, 9).AsTask());
        AssertAssets(world, 1, keys, Destination with { X = 350 });
        Assert.Equal(2, f.Scalar("SELECT area_id FROM characters WHERE character_id=71"));
        Assert.Equal(350, f.Scalar("SELECT pos_x FROM characters WHERE character_id=71"));
        var member = f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId);
        Assert.True(member!.SharesTownPresence);
        Assert.Contains(f.Services.GetRequiredService<RecordedOutbound>().Frames, frame => Type(frame) == 0x0017);

        await Wire(world, 0x03FC, confirm, 8, ordinal: 10);
        AssertAssets(world, 1, keys, Destination with { X = 350 });
        await using var reopened = new LearningFixture(existing: f.Path);
        Assert.Equal(350, reopened.Scalar("SELECT pos_x FROM characters WHERE character_id=71"));
    }

    [Fact]
    public async Task Same_area_move_pushes_the_forced_position_to_both_clients()
    {
        await using var world = await MarriedAsync();
        var nearby = Origin with { X = 260 };
        Move(world, world.Peer, nearby);

        await LocateReplyAsync(world, 72);
        await Wire(world, 0x03FC, ConfirmFor(nearby, TicketSlot(world)), 8);
        AssertAssets(world, 1, 7, nearby);
        var forced = world.F.Services.GetRequiredService<RecordedOutbound>().Entries
            .Where(entry => !entry.IsClose && Type(entry.Frames.Span) == 0x008A).ToArray();
        Assert.Contains(forced, entry => entry.Connection.ConnectionId == world.F.Session.ConnectionId);
        Assert.Contains(forced, entry => entry.Connection.ConnectionId == world.Peer.ConnectionId);
    }

    [Theory]
    [InlineData("wrong partner")]
    [InlineData("offline")]
    [InlineData("other channel")]
    [InlineData("private room")]
    public async Task Unavailable_spouse_sends_native_unavailable_without_a_debit(string reason)
    {
        await using var world = await MarriedAsync();
        var id = reason == "wrong partner" ? 73u : 72u;
        switch (reason)
        {
            case "offline": GoOffline(world.F, world.Peer); break;
            case "other channel": Move(world, world.Peer, Destination, channel: 2); break;
            case "private room": Move(world, world.Peer, new(2, 0, 100, 200, 0), shared: false); break;
        }

        var response = await LocateReplyAsync(world, id);
        var unavailable = new byte[23];
        unavailable[0] = 1;
        Assert.Equal(unavailable, response);
        AssertAssets(world, 2, 7, Origin);
    }

    [Theory]
    [InlineData("no offer")]
    [InlineData("changed area")]
    [InlineData("changed generation")]
    [InlineData("tampered echo")]
    [InlineData("expired")]
    public async Task Invalid_confirmation_does_not_move_or_spend(string reason)
    {
        await using var world = await MarriedAsync();
        var confirm = reason == "no offer" ? ConfirmFor(Destination, TicketSlot(world)) : await LocateAsync(world);
        switch (reason)
        {
            case "changed area": Move(world, world.Peer, Origin); break;
            case "changed generation":
                GoOffline(world.F, world.Peer);
                var replacement = world.F.EnterWorld(2, 72, "spouse-reconnected");
                TestGameplay.Run(world.F.Services, () => world.F.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
                    .Begin(replacement, Destination, 100));
                Move(world, replacement, Destination);
                break;
            case "tampered echo": confirm[26] ^= 1; break;
            case "expired": world.Clock.Now += TimeSpan.FromMinutes(2); break;
        }

        await Wire(world, 0x03FC, confirm, 8);
        AssertAssets(world, 2, 7, Origin);
    }

    [Fact]
    public async Task Failed_position_write_rolls_back_ticket_consumption()
    {
        await using var world = await MarriedAsync();
        var confirm = await LocateAsync(world);
        world.F.Sql("CREATE TRIGGER fail_spouse_move BEFORE UPDATE OF area_id ON characters BEGIN SELECT RAISE(ABORT, 'spouse move'); END;");
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => Wire(world, 0x03FC, confirm, 8).AsTask());
        AssertAssets(world, 2, 7, Origin);
    }

    private static async Task<TravelWorld> MarriedAsync(int keys = 7)
    {
        var world = await ChurchTownAsync(configure: services =>
        {
            services.AddSingleton<ITownDefinitionSource, Towns>();
            services.AddSingleton<IChannelEntryDomainService, Channel>();
            services.AddSingleton<IItemPlacementDefinitionSource, TravelItems>();
            services.AddSingleton<IItemUseRuleDefinitionSource, TravelItems>();
            services.AddSingleton<IStackableActionDefinitionSource, TravelItems>();
            services.AddSingleton<IMarriageHousingContentSource, MarriageHousingTests.Content>();
            services.AddSingleton<ISelectedCharacterCurrentViewDomainService, CurrentViews>();
            services.RemoveAll<IGameCommandOutbox>();
            services.AddSingleton(typeof(IGameCommandOutbox), typeof(ProtocolModule).Assembly.GetType(
                "Dfo.Server.Protocol.Game.GameCommandOutbox", throwOnError: true)!);
        });
        try
        {
            var f = world.F;
            var (ceremony, church) = await PreparedAsync(world);
            Arrive(f, f.Session, church);
            Arrive(f, world.Peer, church);
            world.Clock.Now = church.ReadyUntil;
            Assert.Equal(Dfo.Server.Data.Marriage.MarriageWeddingPhase.Completed,
                (await InTx(f, () => Venue(f).AdvanceAsync(ceremony.Id, default)))!.Wedding.Phase);
            Move(world, f.Session, Origin);
            Move(world, world.Peer, Destination);

            TestGameplay.Run(f.Services, () =>
            {
                f.Services.GetRequiredService<ICharacterContainerDomainService>().Register(f.Session.CharacterId,
                    new PersistentItemContainer(ContainerId.ForCharacter(f.Session.CharacterId, InventoryContainerType.Main),
                        new(InventoryContainerType.Main, 0), f.Services.GetRequiredService<IItemDomainStore>(),
                        f.Services.GetRequiredService<IDomainTransactionAccessor>(), f.Services.GetRequiredService<IItemPlacementRuleService>(),
                        f.Services.GetRequiredService<IItemSlotRuleService>()));
            });
            await InTx(f, () => f.Services.GetRequiredService<IItemDeliveryDomainService>().GrantToInventoryAsync(f.Session.AccountId,
                f.Session.CharacterId, keys == 0 ? [new(TicketId, 2)] : [new(TicketId, 2), new(KeyId, keys)],
                "spouse-travel-test", default, mailOverflow: false, options: ItemDeliveryOptions.FullInventory));
            f.Services.GetRequiredService<RecordedOutbound>().Clear();
            AssertAssets(world, 2, keys, Origin);
            return world;
        }
        catch { await world.DisposeAsync(); throw; }
    }

    private static void Move(TravelWorld world, SelectedSessionIdentity session, CharacterPositionState position, int channel = 1, bool shared = true) =>
        TestGameplay.Run(world.F.Services, () => world.F.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
            .CrossInto(session, new(channel, position.TownId, position.AreaId), position.X, position.Y, shared, position.Direction));

    private static void AssertAssets(TravelWorld world, int tickets, int keys, CharacterPositionState position)
    {
        var f = world.F;
        Assert.Equal(tickets, f.Scalar($"SELECT COALESCE(SUM(count), 0) FROM item_slots WHERE owner_id=71 AND kind='template' AND id={TicketId}"));
        Assert.Equal(keys, f.Scalar($"SELECT COALESCE(SUM(count), 0) FROM item_slots WHERE owner_id=71 AND kind='template' AND id={KeyId}"));
        Assert.Equal(position, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().StandingOf(f.Session)!.Position);
    }

    private static async Task<byte[]> LocateAsync(TravelWorld world)
    {
        var body = await LocateReplyAsync(world, 72);
        Assert.Equal(23, body.Length);
        Assert.Equal(1, body[0]);
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(body.AsSpan(5)));
        Assert.Equal((int)Destination.TownId, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(11)));
        Assert.Equal((int)Destination.AreaId, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(15)));
        Assert.Equal(Destination.X, BinaryPrimitives.ReadInt16LittleEndian(body.AsSpan(19)));
        Assert.Equal(Destination.Y, BinaryPrimitives.ReadInt16LittleEndian(body.AsSpan(21)));
        return ConfirmFor(Destination, TicketSlot(world));
    }

    private static async Task<byte[]> LocateReplyAsync(TravelWorld world, uint partner)
    {
        var body = Enumerable.Repeat((byte)0xA5, 22).ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), partner);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), TicketSlot(world));
        await Wire(world, 0x03FB, body, 7);
        return Assert.Single(world.F.Services.GetRequiredService<RecordedOutbound>().Frames,
            frame => frame[0] == 1 && Type(frame) == 0x03FB)[15..];
    }

    private static int TicketSlot(TravelWorld world) =>
        world.F.Scalar($"SELECT slot_index FROM item_slots WHERE owner_id=71 AND kind='template' AND id={TicketId}");

    private static byte[] ConfirmFor(CharacterPositionState position, int slot)
    {
        var body = Enumerable.Repeat((byte)0xC3, 34).ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), slot);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), position.TownId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(22), position.AreaId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(26), position.X);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(30), position.Y);
        return body;
    }

    private static ValueTask Wire(TravelWorld world, ushort type, byte[] body, ushort sequence, long? ordinal = null)
    {
        var services = world.F.Services;
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
            { InboundOrdinal = ordinal ?? sequence, SequenceIsFresh = ordinal is null }.WithRawBody(body);
        var registration = services.GetServices<GameMessageDecoderRegistration>().Single(x => x.Selector == 1 && x.Type == type);
        var request = ((IGameMessageDecoder)services.GetRequiredService(registration.DecoderType)).Decode(metadata, body)!;
        return services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(
            MarriageTestCommands.Dispatch(services, world.F.Session), request, default);
    }

    private static ushort Type(ReadOnlySpan<byte> frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame[1..]);

    private sealed class CurrentViews : ISelectedCharacterCurrentViewDomainService
    {
        public async ValueTask<SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken ct)
        {
            var view = await CharacterEntryInventoryTests.CreateLifecycleResultAsync(session.AccountId, session.CharacterId.Value, 0);
            return view with
            {
                CharacterEntry = view.CharacterEntry with { Public = view.CharacterEntry.Public with { Identity = new(0, 0, 0) } },
            };
        }
    }

    private sealed class Channel : IChannelEntryDomainService
    {
        public ValueTask<ChannelEntryIdentity> ResolveAsync(int port, CancellationToken ct) =>
            ValueTask.FromResult(new ChannelEntryIdentity(1, port, ChannelEntryKind.General));
        public ValueTask<ChannelAdmissionRefusal?> RefuseAsync(ChannelEntryIdentity channel, AccountId account,
            CharacterId character, int level, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ChannelLoginEntry> ResolveLoginAsync(int port, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Towns : ITownDefinitionSource
    {
        private readonly ChurchTestTowns church = new();
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) => church.GetAllAsync(ct);
        public async ValueTask<TownDefinition?> GetAsync(int id, CancellationToken ct) =>
            await church.GetAsync(id, ct) is { } town ? town with
            {
                Areas = [.. town.Areas, new(2, "road.map", TownAreaKind.Normal, -1, -1)],
            } : null;
        public ValueTask<MapGeometry?> GetMapGeometryAsync(string path, CancellationToken ct) => church.GetMapGeometryAsync(path, ct);
    }

    private sealed class TravelItems : IItemUseRuleDefinitionSource, IStackableActionDefinitionSource, IItemPlacementDefinitionSource
    {
        public ValueTask<ItemUseRule?> GetAsync(int item, CancellationToken ct) =>
            ValueTask.FromResult<ItemUseRule?>(new(true, 1000, 0, 1, ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere));
        ValueTask<StackableActionDefinition?> IStackableActionDefinitionSource.GetAsync(int item, CancellationToken ct) =>
            ValueTask.FromResult<StackableActionDefinition?>(item == TicketId
                ? new(StackableActionDefinition.PartnerTeleportAction, 1, int.MaxValue, 0, true) : null);
        ValueTask<ItemPlacement?> IItemPlacementDefinitionSource.GetAsync(int item, CancellationToken ct) =>
            ValueTask.FromResult<ItemPlacement?>(item == KeyId
                ? new(2, 1000, new(BusinessInventorySpace.Quest, 0, 55))
                : new(2, 1000, new(BusinessInventorySpace.Consumable, 0, 55)));
    }
}
