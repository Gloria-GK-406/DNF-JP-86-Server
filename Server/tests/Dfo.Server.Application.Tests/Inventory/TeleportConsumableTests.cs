using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Teleport;
using Dfo.Server.Abstractions.Networking;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class TeleportConsumableTests
{
    private static readonly CharacterPositionState Start = new(0, 0, 12, 34, 5);
    private static readonly CharacterPositionState Destination = new(11, 3, 474, 234, 0);
    internal static ShopFixture Fixture(Action<IServiceCollection>? configure = null)
    {
        var f = new ShopFixture(s =>
        {
            s.AddSingleton<ITeleportConsumableDefinitionSource>(new Definitions());
            s.AddSingleton<IItemUseRuleDefinitionSource>(new UseRules());
            s.AddSingleton<ITownDefinitionSource>(new Towns());
            s.AddSingleton<ISelectedCharacterCurrentViewDomainService>(new CurrentView());
            configure?.Invoke(s);
        });
        f.SetLevel(2);
        TestGameplay.Run(f.Services, () =>
        {
            f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(f.Session, Start, 100);
        });
        return f;
    }
    internal static ValueTask Send(ShopFixture f, ushort sequence = 7, short slot = 65, int item = 2000, byte town = 11,
        byte reserved = 0, short x = short.MaxValue, byte area = 0) => EffectRequestTransport.Send(f,
            new TeleportRequest(new(1, 0x00ED, 0, sequence), slot, item, reserved, town, area, x, short.MaxValue));

    [Theory]
    [InlineData(65)]
    [InlineData(3)]
    public async Task Potion_consumption_position_and_cooldown_commit_then_only_current_state_replays(short slot)
    {
        using var f = Fixture();
        await f.Seed(slot, 2000, 2);
        f.Sender.BeforeSend = () =>
        {
            Assert.Equal(1, f.Count(2000));
            Assert.Equal(11, f.Scalar("SELECT town_id FROM characters WHERE character_id=1"));
            Assert.Equal(Destination, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
        };
        await Send(f, slot: slot);
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(Destination, f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.Position);
            Assert.False(f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.SharesTownPresence);
        });
        Assert.Single(f.Sender.Messages.OfType<TeleportCooldownNotification>());
        await Send(f, slot: slot);
        Assert.Equal(1, f.Count(2000));
        Assert.Single(f.Sender.Messages.OfType<TeleportCooldownNotification>());
        await Send(f, sequence: 8, slot: slot);
        Assert.Equal(1, f.Count(2000));
        Assert.Single(f.Sender.Messages.OfType<TeleportResponse>());
        f.Sender.BeforeSend = null;
        f.Clock.Advance(TimeSpan.FromSeconds(11));
        await Send(f, sequence: 9, slot: slot);
        Assert.Equal(0, f.Count(2000));
    }

    [Fact]
    public async Task Marked_teleport_keeps_the_original_persistent_deadline_when_replayed()
    {
        using var f = Fixture(services => services.AddSingleton<IItemUseRuleDefinitionSource>(new UseRules(persistent: true)));
        await f.Seed(65, 2000, 2);
        var deadline = f.Clock.GetUtcNow().AddSeconds(10);

        await Send(f);
        Assert.Equal(10, Assert.Single(f.Sender.Messages.OfType<TeleportCooldownNotification>()).Seconds);
        Assert.Equal(1, f.Count(2000));
        TestGameplay.Run(f.Services, () =>
            Assert.False(f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
                .IsCoolingDown(f.Session.CharacterId, ItemCooldownKey.ForItem(2000))));

        f.Clock.Advance(TimeSpan.FromSeconds(3));
        await Send(f);
        await Send(f, sequence: 8);
        Assert.Equal(1, f.Count(2000));
        Assert.Single(f.Sender.Messages.OfType<TeleportCooldownNotification>());
        var snapshot = await TestGameplay.RunAsync(f.Services, () => f.Services.GetRequiredService<IItemUsageDomainService>()
            .GetSnapshotAtAsync(f.Session.CharacterId, f.Clock.GetUtcNow(), default).AsTask());
        Assert.Equal(deadline, Assert.Single(snapshot).CooldownUntil);
    }

    [Fact]
    public async Task Position_write_failure_preserves_the_store_until_retry_closes_its_exact_visit()
    {
        using var f = Fixture(); await f.Seed(65, 2000, 2);
        var stores = f.Services.GetRequiredService<IExpertStoreDomainService>();
        var (store, visitor) = await TestGameplay.RunAsync(f.Services, async () =>
        {
            var guest = await TowerSourceMembers.AddAsync(f, 3, 2, 2, 4000);
            var area = f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.Area;
            var opened = Assert.IsType<ExpertStoreSnapshot>(stores.TryOpen(f.Session, area,
                new(ExpertStoreKind.DisjointMachine, [], 0, 0, 0, 0)));
            Assert.True(stores.Enter(guest, opened));
            return (opened, guest);
        });
        f.Sql("CREATE TRIGGER fail_teleport BEFORE UPDATE OF town_id ON characters BEGIN SELECT RAISE(ABORT,'teleport failure'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => Send(f).AsTask());
        Assert.Equal(2, f.Count(2000));
        Assert.Equal(0, f.Scalar("SELECT town_id FROM characters WHERE character_id=1"));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(Start, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
            Assert.False(f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().IsCoolingDown(f.Session.CharacterId, ItemCooldownKey.ForItem(2000)));
        });
        Assert.Empty(f.Sender.Messages);
        Assert.Same(store, stores.Visiting(visitor)?.Store);
        Assert.Empty(f.Sender.Outbound.MessagesFor(visitor.ConnectionId));
        f.Sql("DROP TRIGGER fail_teleport"); await Send(f);
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(1, f.Count(2000)); Assert.Equal(Destination, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
        });
        Assert.Null(stores.Visiting(visitor));
        Assert.Equal(f.Session.WireUserId, Assert.Single(f.Sender.Outbound.MessagesFor(visitor.ConnectionId)
            .OfType<Dfo.Server.Protocol.Game.StateSynchronization.ExpertStoreClosedMessage>()).OwnerUserId);
        await Send(f);
        Assert.Single(f.Sender.Outbound.MessagesFor(visitor.ConnectionId)
            .OfType<Dfo.Server.Protocol.Game.StateSynchronization.ExpertStoreClosedMessage>());
    }

    [Fact]
    public async Task Old_teleport_replay_after_another_move_projects_only_the_current_location()
    {
        using var f = Fixture(); await f.Seed(65, 2000, 2);
        await Send(f);
        var current = new CharacterPositionState(2, 3, 100, 200, 1);
        var areas = f.Services.GetRequiredService<ITownAreaDomainService>();
        TestGameplay.Run(f.Services, () =>
        {
            areas.TransferExact(f.Session, new(1, 2, 3), current, false);
            f.SetLevel(2);
            f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(f.Session, current, 100);
        });
        f.Sender.Messages.Clear();
        await Send(f);
        Assert.Equal(1, f.Count(2000));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(current, areas.Find(f.Session.CharacterId)!.Position);
            Assert.Equal(current, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
        });
        var projected = Assert.Single(f.Sender.Messages, x => x.MessageType == ServerMessageType.GameUserArea);
        var registration = f.Services.GetServices<ServerMessageEncoderRegistration>().Single(x => x.MessageType == projected.GetType());
        var frame = Assert.Single(((IServerMessageEncoder)f.Services.GetRequiredService(registration.EncoderType)).Encode(projected)).ToArray();
        Assert.Equal(new byte[] { current.TownId, current.AreaId, 100, 0, 200, 0 }, frame[17..23]);
        Assert.Empty(f.Sender.Messages.OfType<TeleportCooldownNotification>());
    }

    [Fact]
    public async Task Lost_notification_replay_repairs_town_membership_without_consuming_again()
    {
        using var f = Fixture(); await f.Seed(65, 2000, 2);
        f.Sender.FailBatch = true;
        var failure = await Assert.ThrowsAsync<Dfo.Server.Abstractions.Transactions.TransactionOutcomeUncertainException>(() => Send(f).AsTask());
        Assert.IsType<IOException>(failure.InnerException);
        Assert.True(f.Services.GetRequiredService<Dfo.Server.Application.Commands.SelectedSessionSafety>().IsBlocked(f.Connection));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(1, f.Count(2000)); Assert.Equal(Destination, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
            Assert.Equal(Destination, f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.Position);
        });
        f.Sender.FailBatch = false; await Send(f);
        Assert.Equal(1, f.Count(2000));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(Destination, f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.Position);
        });
    }

    [Theory]
    [InlineData(2001, 11, 0, 32767)]
    [InlineData(2000, 1, 0, 32767)]
    [InlineData(2000, 11, 1, 32767)]
    [InlineData(2000, 11, 0, 100)]
    public async Task Invalid_item_destination_or_wire_variant_preserves_assets(int item, byte town, byte reserved, short x)
    {
        using var f = Fixture(); await f.Seed(65, 2000, 2);
        await Send(f, item: item, town: town, reserved: reserved, x: x);
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(2, f.Count(2000)); Assert.Equal(Start, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
        });
    }

    [Theory]
    [InlineData(NpcPotion, 3, true)]
    [InlineData(NpcPotion, 4, false)]
    [InlineData(NpcPotion, 0, false)]
    [InlineData(UnplacedNpcPotion, 3, false)]
    public async Task Npc_potion_lands_beside_its_registered_npc_only_when_asked_for_that_npcs_area(int item, byte area, bool lands)
    {
        using var f = Fixture(services => services.AddNpcTeleportDestination<NpcBesideGate>());
        await f.Seed(65, item, 2);
        await Send(f, item: item, area: area, x: area == 0 ? short.MaxValue : (short)1);
        Assert.Equal(lands ? 1 : 2, f.Count(item));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(lands ? NpcBesideGate.Landing : Start,
                f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
            if (lands)
                Assert.True(f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!.SharesTownPresence);
        });
    }

    [Fact]
    public void An_npc_with_two_teleport_owners_fails_when_the_table_is_built()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new Dfo.Server.Application.Inventory.NpcTeleportDestinations([new NpcBesideGate(), new NpcBesideGate()]));
        Assert.Contains($"NPC {NpcBesideGate.Npc}", failure.Message);
    }

    [Fact]
    public async Task Destination_level_requirement_and_dungeon_state_refuse_without_consuming()
    {
        using var f = Fixture(); await f.Seed(65, 2000, 2);
        f.Sql($"UPDATE characters SET level=1,exp={f.ExperienceForLevel(1)} WHERE character_id=1"); await Send(f);
        Assert.Equal(2, f.Count(2000));
        f.Sql($"UPDATE characters SET level=2,exp={f.ExperienceForLevel(2)} WHERE character_id=1");
        var cell = new MazeCell(0, 0);
        f.InTransaction(() => f.Services.DungeonRuns().PreparePartyEntry(
            [new(f.Session.AccountId, f.Session.CharacterId, 0, true)],
            new(144, 0, 1, 1, cell, cell, 55611, 0, new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(55611)}), 0));
        await Send(f, sequence: 8); Assert.Equal(2, f.Count(2000));
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(Start, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
        });
    }

    [Fact]
    public async Task A_previous_town_member_from_another_generation_cannot_start_a_teleport()
    {
        var writes = new TeleportProtocolCommandFlowTests.UnitTrace();
        using var f = Fixture(services =>
        {
            var d = services.Last(x => x.ServiceType == typeof(Dfo.Server.Application.Commands.ICommandWorkUnits));
            services.AddScoped<Dfo.Server.Application.Commands.ICommandWorkUnits>(p => new TeleportProtocolCommandFlowTests.ObserveUnits(
                (Dfo.Server.Application.Commands.ICommandWorkUnits)(d.ImplementationFactory?.Invoke(p) ?? ActivatorUtilities.CreateInstance(p,d.ImplementationType!)), writes));
        });
        await f.Seed(65, 2000, 2);
        TownAreaMember previous = null!;
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var areas = f.Services.GetRequiredService<ITownAreaDomainService>();
            var replacement = f.Session with { ConnectionGeneration = f.Session.ConnectionGeneration + 1 };
            areas.Enter(new(replacement, new(1, 0, 0), Start, true));
            previous = Assert.IsType<TownAreaMember>(areas.Find(f.Session.CharacterId));
            Assert.False(previous.Session == f.Session);
            var views = f.Services.GetRequiredService<ISelectedCharacterCurrentViewDomainService>();
            Assert.NotNull(await views.TryLoadAsync(f.Session, default));
        });
        await Send(f);
        TestGameplay.Run(f.Services, () =>
        {
            Assert.Equal(Start, f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(f.Session.CharacterId));
            Assert.False(f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().IsCoolingDown(
                f.Session.CharacterId, ItemCooldownKey.ForItem(2000)));
            Assert.Equal(previous, f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId));
        });
        Assert.Empty(f.Sender.Messages);
        Assert.Equal(0, writes.Main);
        Assert.Equal(2, f.Count(2000));
        Assert.Equal(0, f.Scalar("SELECT town_id FROM characters WHERE character_id=1"));
        Assert.Empty(f.Sender.Messages);
    }

    private const int NpcPotion = 3100;
    private const int UnplacedNpcPotion = 3101;

    private sealed class Definitions : ITeleportConsumableDefinitionSource
    {
        public ValueTask<TeleportConsumableDefinition?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<TeleportConsumableDefinition?>(itemId switch
            {
                2000 => new([11]),
                NpcPotion => new([11], NpcBesideGate.Npc),
                UnplacedNpcPotion => new([11], NpcBesideGate.Npc + 1),
                _ => null,
            });
    }

    private sealed class NpcBesideGate : Dfo.Server.Application.Inventory.INpcTeleportDestination
    {
        internal const int Npc = 77;
        internal static readonly CharacterPositionState Landing = new(11, 3, 500, 260, 0);

        public int NpcId => Npc;

        public ValueTask<CharacterPositionState?> DestinationAsync(int itemId, byte townId, DateTimeOffset at, CancellationToken ct) =>
            ValueTask.FromResult<CharacterPositionState?>(townId == Landing.TownId ? Landing : null);
    }
    private sealed class UseRules(bool persistent = false) : IItemUseRuleDefinitionSource
    {
        public ValueTask<ItemUseRule?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<ItemUseRule?>(new(true, 10000, 0, 1, ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere, false)
            {
                CooldownMaintenance = new(false, false, persistent),
            });
    }
    private sealed class Towns : ITownDefinitionSource
    {
        public ValueTask<TownDefinition?> GetAsync(int town, CancellationToken ct) =>
            ValueTask.FromResult<TownDefinition?>(town == 11 ? new(11, "素喃", [new TownAreaDefinition(3, "gate.map", TownAreaKind.Gate, 474, 234) { MinimumLevel = 2 }]) : null);
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<MapGeometry?> GetMapGeometryAsync(string map, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class CurrentView : ISelectedCharacterCurrentViewDomainService
    {
        public ValueTask<SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken ct) =>
            ValueTask.FromResult<SelectCharacterResult?>(new(null!, null!, null!, null!, null!,
                new(DateTimeOffset.UnixEpoch, null!, new(1, new(0, 0, 12, 34, 5, 3, false), true, SkillGroup.Pve)), null!));
    }
}
