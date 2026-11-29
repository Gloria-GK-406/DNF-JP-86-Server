using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class NpcFavorGiftTests
{
    private const int Npc = 78;
    private const int ClearCube = 3037;

    [Fact]
    public async Task Registered_gift_updates_points_and_inventory_before_ack_and_survives_reselection()
    {
        using var f = Fixture();
        await f.SeedShared(ClearCube, 350);
        var seq = EffectRequestTransport.FreshSequence(f);
        f.Sender.BeforeSend = () =>
        {
            Assert.Equal(250, f.SharedCount(ClearCube));
            Assert.Equal(100, Points(f, 1));
        };
        await Send(f, seq);
        f.Sender.BeforeSend = null;
        var frames = f.Sender.Batches.Last().Frames;
        Assert.Equal(2, frames.Length);
        Assert.Equal(new byte[] { 1, 0, 78, 0, 0, 0, 100, 0, 100, 0, 0, 0, 1 }, frames[0][15..]);
        Assert.Equal(0x032A, BinaryPrimitives.ReadUInt16LittleEndian(frames[0].AsSpan(1)));
        Assert.Equal(0, frames[1][0]);
        Assert.Equal(0x000E, BinaryPrimitives.ReadUInt16LittleEndian(frames[1].AsSpan(1)));
        Assert.Equal(358, BinaryPrimitives.ReadUInt16LittleEndian(frames[1].AsSpan(18)));
        Assert.Equal(ClearCube, BinaryPrimitives.ReadInt32LittleEndian(frames[1].AsSpan(20)));
        Assert.Equal(250, BinaryPrimitives.ReadInt32LittleEndian(frames[1].AsSpan(24)));

        await Send(f, seq);
        Assert.Equal(250, f.SharedCount(ClearCube));
        Assert.Equal(2, f.Sender.Messages.Count);

        f.Select(2);
        await Send(f);
        Assert.Equal(100, Points(f, 2));
        Assert.Equal(100, Points(f, 1));
        TestGameplay.Run(f.Services, () => f.Services.GetRequiredService<ICharacterContainerDomainService>().Clear(new(1)));
        f.Select(1);
        await Send(f);
        Assert.Equal(200, Points(f, 1));
        Assert.Equal(100, Points(f, 2));
        Assert.Equal(50, f.SharedCount(ClearCube));
    }

    [Fact]
    public async Task Snapshot_restores_selected_character_and_rolls_over_daily_usage_without_writing()
    {
        using var f = Fixture();
        await f.SeedShared(ClearCube, 100);
        await Send(f);

        var favor = f.Services.GetRequiredService<INpcFavorDomainService>();
        Assert.Equal(new NpcFavorSnapshotEntry(Npc, 100, 1),
            Assert.Single(await favor.GetSnapshotAsync(new(1), f.Clock.GetUtcNow(), default)));
        Assert.Empty(await favor.GetSnapshotAsync(new(2), f.Clock.GetUtcNow(), default));

        f.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(new NpcFavorSnapshotEntry(Npc, 100, 0),
            Assert.Single(await favor.GetSnapshotAsync(new(1), f.Clock.GetUtcNow(), default)));
        Assert.Equal(1, Used(f));
        Assert.Equal(0, f.SharedCount(ClearCube));
    }

    [Fact]
    public async Task Bad_gifts_do_not_change_state_and_parallel_requests_cannot_overdraw()
    {
        using var f = Fixture();
        await f.SeedShared(ClearCube, 99);
        await Send(f);
        Assert.Equal(99, f.SharedCount(ClearCube));
        await f.SeedShared(ClearCube, 100);
        f.SetLevel(19);
        await Send(f);
        f.SetLevel(20);
        await Send(f, npc: 99);
        await Send(f, slot: 359); // no gold cube
        await Send(f, slot: 121); // ordinary material slot
        await Send(f, space: 0);
        await Send(f, operation: 1);
        await Send(f, npc: 79); // eligible definition but absent from the current map
        Assert.Equal(0, Points(f, 1));
        Assert.Equal(100, f.SharedCount(ClearCube));
        Assert.Empty(f.Sender.Messages);

        var seq = EffectRequestTransport.FreshSequence(f);
        await Task.WhenAll(Send(f, seq).AsTask(), Send(f, (ushort)(seq + 1)).AsTask());
        Assert.Equal(0, f.SharedCount(ClearCube));
        Assert.Equal(100, Points(f, 1));
        var frames = f.Sender.Batches.Last().Frames;
        Assert.Equal(2, frames.Length);
        Assert.Equal(358, BinaryPrimitives.ReadUInt16LittleEndian(frames[1].AsSpan(18)));
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(frames[1].AsSpan(20)));
        Assert.Equal(2, f.Sender.Messages.Count);
    }

    [Fact]
    public async Task Daily_refusal_keeps_points_and_stock_next_period_resets_usage()
    {
        using var f = Fixture();
        await f.SeedShared(ClearCube, 700);
        for (var index = 0; index < 5; index++) await Send(f);
        Assert.Equal(500, Points(f, 1));
        Assert.Equal(5, Used(f));
        await Send(f);
        Assert.Equal(new byte[] { 0, 0x66 }, f.Sender.Outbound.Frames.Last()[15..]);
        Assert.Equal(200, f.SharedCount(ClearCube));
        Assert.Equal(500, Points(f, 1));

        f.Clock.Advance(TimeSpan.FromDays(1));
        await Send(f);
        Assert.Equal(1, Used(f));
        Assert.Equal(600, Points(f, 1));
        Assert.Equal(100, f.SharedCount(ClearCube));
    }

    [Fact]
    public async Task Failed_favor_write_rolls_back_inventory_and_suppresses_success()
    {
        using var f = Fixture();
        await f.SeedShared(ClearCube, 100);
        f.Sql("""
            CREATE TRIGGER refuse_favor BEFORE INSERT ON character_npc_favor
            BEGIN SELECT RAISE(ABORT,'test favor failure'); END;
            """);
        await Assert.ThrowsAsync<SqliteException>(() => Send(f).AsTask());
        Assert.Equal(100, f.SharedCount(ClearCube));
        Assert.Equal(0, Points(f, 1));
        Assert.Empty(f.Sender.Messages);
        f.Sql("DROP TRIGGER refuse_favor;");
        await Send(f);
        Assert.Equal(0, f.SharedCount(ClearCube));
        Assert.Equal(100, Points(f, 1));
    }

    private static ShopFixture Fixture()
    {
        var f = new ShopFixture(services =>
        {
            services.AddSingleton<INpcFavorDefinitionSource, GiftContent>();
            services.AddSingleton<ITownDefinitionSource, TownContent>();
        });
        f.SetLevel(20);
        return f;
    }

    private static ValueTask Send(ShopFixture f, ushort? sequence = null, int npc = Npc, ushort slot = 358,
        byte space = 0x24, byte operation = 0)
    {
        var body = new byte[8];
        body[0] = operation;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), npc);
        body[5] = space;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(6), slot);
        return EffectRequestTransport.SendRaw(f, new(1, 0x032A, 0, sequence ?? EffectRequestTransport.FreshSequence(f)), body);
    }

    private static int Points(ShopFixture f, int character) =>
        f.Scalar($"SELECT points FROM character_npc_favor WHERE character_id={character} AND npc_id={Npc}");

    private static int Used(ShopFixture f) =>
        f.Scalar($"SELECT gifts_used FROM character_npc_favor WHERE character_id=1 AND npc_id={Npc}");

    private sealed class GiftContent : INpcFavorDefinitionSource
    {
        public NpcFavorGiftContent Gifts() => new(20, 100, 5, new Dictionary<int, NpcGiftPointRange> { [ClearCube] = new(100, 100) },
            new Dictionary<int, int> { [Npc] = 110_000, [79] = 40_000 },
            new Dictionary<int, int> { [178] = Npc });
    }

    private sealed class TownContent : ITownDefinitionSource
    {
        private static readonly TownDefinition Town = new(0, "fixture", [new(0, "fixture.map", TownAreaKind.Gate, 0, 0)]);
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([Town]);
        public ValueTask<TownDefinition?> GetAsync(int townId, CancellationToken ct) =>
            ValueTask.FromResult<TownDefinition?>(townId == Town.TownId ? Town : null);
        public ValueTask<MapGeometry?> GetMapGeometryAsync(string mapPath, CancellationToken ct) =>
            ValueTask.FromResult<MapGeometry?>(mapPath == "fixture.map"
                ? new([], []) { NpcPositions = [new(0, 0) { NpcId = 178 }] } : null);
    }
}
