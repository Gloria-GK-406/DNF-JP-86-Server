using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class PublicUpgradeWireTests
{
    private static CharacterizationOptions Enabled() => new()
    {
        Clock = TimeProvider.System,
        Settings = new Dictionary<string, string?>
        {
            ["PublicUpgrade:Enabled"] = "true",
            ["PublicUpgrade:TownId"] = "1",
            ["PublicUpgrade:AreaId"] = "1",
        },
    };

    [PvfFact]
    public async Task Town_room_acknowledges_creation_before_discovery_and_host_details()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(Enabled(), ct);
        var (owner, observer) = await TwoPlayersInTownAsync(server, ct);
        using var host = owner;
        using var viewer = observer;
        var before = host.Frames.Count();
        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer);
        Assert.Collection(host.Frames.Skip(before).Where(frame =>
            frame.Is(1, 0x0241) || frame.Is(0, 0x020D) || frame.Is(0, 0x0200)),
            ack => Assert.True(ack.Is(1, 0x0241) && ack.Body.SequenceEqual(new byte[] { 1 })),
            created => Assert.True(created.Is(0, 0x020D)),
            details => Assert.True(details.Is(0, 0x0200)));
        Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x020D));
    }

    [PvfFact]
    public async Task Live_room_transfers_gifts_and_settles_a_started_upgrade_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(Enabled(), ct);
        var (owner, spectator) = await TwoPlayersInTownAsync(server, ct);
        using var host = owner;
        using var viewer = spectator;
        var hostSession = server.Services.GetRequiredService<ISelectedSessionDomainService>().FindByWireUserId(host.WireUserId)!;
        var viewerSession = server.Services.GetRequiredService<ISelectedSessionDomainService>().FindByWireUserId(viewer.WireUserId)!;
        const int weapon = 101010339, cube = 3037;
        var grant = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
            server.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(hostSession.CharacterId, weapon, 1, ct)));
        var equippedSlot = Assert.Single(grant.Items).Slot;
        var slot = (ushort)A21InventoryLayout.ToGameSlot(equippedSlot).Index;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var container = server.Services.GetRequiredService<IBusinessInventorySlotDomainService>()
                .Get(hostSession.CharacterId, equippedSlot).Container;
            var equipment = (await container.GetAsync(equippedSlot.Index, ct))!;
            await container.UpdateAsync(equipment, item => item with { Durability = 45 }, ct);
            await container.FlushAsync(ct);
            return true;
        }));
        foreach (var session in new[] { hostSession, viewerSession })
            await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
                server.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(session.CharacterId, cube, 400, ct)));
        await server.ExecuteSqlAsync("UPDATE character_stats SET carried_gold = 100000, gold_carry_limit = 1000000", ct);

        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer);
        var room = BinaryPrimitives.ReadUInt16LittleEndian(Assert.Single(viewer.Frames, frame => frame.Is(0, 0x020D)).Body);
        using var onlooker = await server.EnterWorldAsync("onlooker", "upgrade-onlooker", "Onlooker", ct);
        await onlooker.MoveToSharedAreaAsync(ct);
        Assert.Contains(onlooker.Frames, frame => frame.Is(0, 0x020A));
        await viewer.SendAsync(0x0243, [.. U16(room), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Contains(host.Frames, frame => frame.Is(0, 0x020B));

        await host.SendAsync(0x024D, [.. U32(weapon), .. U16(slot)], ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x000E) && frame.Body[0] == 30);
        Assert.DoesNotContain(onlooker.Frames, frame => frame.Is(0, 0x000E) && frame.Body[0] == 30);

        await viewer.SendAsync(0x0245, [2, .. U32(0), .. U32(200), .. U32(cube), .. U32(401)], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal(100000, await GoldAsync(host.WireUserId));
        Assert.Equal(100000, await GoldAsync(viewer.WireUserId));
        Assert.Contains(viewer.Frames, frame => frame.Is(1, 0x0245) && frame.Body[0] == 0);
        byte[] gift = [2, .. U32(0), .. U32(200), .. U32(cube), .. U32(4)];
        var sequence = checked((ushort)(viewer.LastOutboundSequence + 1));
        await viewer.SendAsync(0x0245, gift, ct);
        await FenceAllAsync(ct, viewer, host, onlooker);
        Assert.Contains(viewer.Frames, frame => frame.Is(1, 0x0245) && frame.Body[0] == 1);
        await viewer.SendAsync(0x0245, gift, ct, sequence);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal(100200, await GoldAsync(host.WireUserId));
        Assert.Equal(99800, await GoldAsync(viewer.WireUserId));
        var accounts = server.Services.GetRequiredService<IAccountInventoryEntryDomainService>();
        Assert.Equal(404, (await accounts.LoadAsync(hostSession.AccountId, hostSession.CharacterId, ct))
            .VirtualResources.Single(value => value.SlotIndex == 358).Value);
        Assert.Equal(396, (await accounts.LoadAsync(viewerSession.AccountId, viewerSession.CharacterId, ct))
            .VirtualResources.Single(value => value.SlotIndex == 358).Value);
        Assert.Equal(2, host.Frames.Count(frame => frame.Is(0, 0x0204)));
        Assert.DoesNotContain(onlooker.Frames, frame => frame.Is(0, 0x0204) || frame.Is(0, 0x0205));

        byte[] reinforce = [0, 0, .. U16(slot), .. U32(weapon), .. U16(358), 0xFF, 0xFF, .. U32(0)];
        await host.SendAsync(0x024E, [], ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x0208) && frame.Body.IsEmpty);
        Assert.DoesNotContain(onlooker.Frames, frame => frame.Is(0, 0x0208));
        await host.SendAsync(0x024F, [], ct);
        await host.SendAsync(0x0050, reinforce, ct);
        await FenceAllAsync(ct, host, viewer);
        Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x0209));
        Assert.Equal(100200, await GoldAsync(host.WireUserId));

        await host.SendAsync(0x024E, [], ct);
        await host.FenceAsync(ct);
        var settleSequence = checked((ushort)(host.LastOutboundSequence + 1));
        var beforeSettlement = host.Frames.Count();
        await host.SendAsync(0x0050, reinforce, ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        var settlement = Assert.Single(host.Frames.Skip(beforeSettlement), frame => frame.Is(1, 0x0050));
        Assert.True(settlement.Body[0] == 1, $"Reinforcement ACK: {Convert.ToHexString(settlement.Body)}");
        Assert.Single(viewer.Frames, frame => frame.Is(0, 0x0201));
        Assert.Single(onlooker.Frames, frame => frame.Is(0, 0x0201));
        var settledGold = await GoldAsync(host.WireUserId);
        Assert.True(settledGold < 100200);
        await host.SendAsync(0x0050, reinforce, ct, settleSequence);
        await FenceAllAsync(ct, host, viewer);
        Assert.Equal(settledGold, await GoldAsync(host.WireUserId));
        Assert.Single(viewer.Frames, frame => frame.Is(0, 0x0201));

        await viewer.SendAsync(0x0244, [], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Contains(host.Frames, frame => frame.Is(0, 0x020C));
        await viewer.SendAsync(0x0243, [.. U16(room), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        await host.SendAsync(0x024E, [], ct);
        await host.FenceAsync(ct);
        await host.SendAsync(0x0242, [], ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x020E));
        Assert.Contains(onlooker.Frames, frame => frame.Is(0, 0x020E));
        var beforeDelayed = host.Frames.Count();
        await host.SendAsync(0x0050, reinforce, ct);
        await host.FenceAsync(ct);
        var delayed = Assert.Single(host.Frames.Skip(beforeDelayed), frame => frame.Is(1, 0x0050));
        Assert.Equal<byte>([0, 4], delayed.Body.ToArray());
        Assert.Equal(settledGold, await GoldAsync(host.WireUserId));

        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer);
        var reopened = BinaryPrimitives.ReadUInt16LittleEndian(viewer.Frames.Last(frame => frame.Is(0, 0x020D)).Body);
        Assert.NotEqual(room, reopened);
        await viewer.SendAsync(0x0243, [.. U16(reopened), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        host.Dispose();
        await viewer.ReadUntilAsync(frame => frame.Is(0, 0x020E)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == reopened, ct);
        await onlooker.ReadUntilAsync(frame => frame.Is(0, 0x020E)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == reopened, ct);
        Assert.Equal(99800, await GoldAsync(viewer.WireUserId));

        async Task<long> GoldAsync(ushort id)
        {
            await using var connection = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT carried_gold FROM character_stats WHERE character_id = $id";
            command.Parameters.AddWithValue("$id", id);
            return Convert.ToInt64(await command.ExecuteScalarAsync(ct));
        }
    }
}
