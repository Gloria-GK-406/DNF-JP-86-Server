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
    public async Task A_peer_crossing_changes_only_its_actor_for_live_room_members()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(Enabled(), ct);
        var (owner, spectator) = await TwoPlayersInTownAsync(server, ct);
        using var host = owner;
        using var viewer = spectator;
        using var passerby = await server.EnterWorldAsync("passerby", "upgrade-passerby", "Passerby", ct);
        await passerby.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, passerby, host, viewer);

        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer, passerby);
        var room = BinaryPrimitives.ReadUInt16LittleEndian(Assert.Single(viewer.Frames, frame => frame.Is(0, 0x020D)).Body);
        byte[] join = [.. U16(room), .. U16(host.WireUserId)];
        await viewer.SendAsync(0x0243, join, ct);
        await FenceAllAsync(ct, viewer, host);

        var hostBefore = host.Frames.Count();
        var viewerBefore = viewer.Frames.Count();
        await CrossToPrivateGateAsync(passerby);
        await FenceAllAsync(ct, passerby, host, viewer);
        AssertPeerArea(host, hostBefore, passerby.WireUserId, area: 0);
        AssertPeerArea(viewer, viewerBefore, passerby.WireUserId, area: 0);

        hostBefore = host.Frames.Count();
        viewerBefore = viewer.Frames.Count();
        await passerby.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, passerby, host, viewer);
        AssertPeerArea(host, hostBefore, passerby.WireUserId, area: 1);
        AssertPeerArea(viewer, viewerBefore, passerby.WireUserId, area: 1);

        hostBefore = host.Frames.Count();
        var passerbyBefore = passerby.Frames.Count();
        viewerBefore = viewer.Frames.Count();
        await CrossToPrivateGateAsync(viewer);
        await FenceAllAsync(ct, viewer, host, passerby);
        AssertPeerArea(host, hostBefore, viewer.WireUserId, area: 0);
        Assert.Contains(host.Frames.Skip(hostBefore), frame => frame.Is(0, 0x020C)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == viewer.WireUserId);
        AssertPeerArea(passerby, passerbyBefore, viewer.WireUserId, area: 0);
        Assert.Contains(viewer.Frames.Skip(viewerBefore), frame => frame.Is(0, 0x0018));

        passerbyBefore = passerby.Frames.Count();
        viewerBefore = viewer.Frames.Count();
        await viewer.MoveToSharedAreaAsync(ct);
        await FenceAllAsync(ct, viewer, passerby);
        AssertPeerArea(passerby, passerbyBefore, viewer.WireUserId, area: 1);
        var roster = Assert.Single(viewer.Frames.Skip(viewerBefore), frame => frame.Is(0, 0x0018));
        Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(roster.Body[2..]));
        await viewer.SendAsync(0x0243, join, ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal(1, viewer.Frames.Last(frame => frame.Is(1, 0x0243)).Body[0]);

        Task CrossToPrivateGateAsync(WireClient player) =>
            player.SendAsync(0x0024, Convert.FromHexString("01003E07FF00050100000000000000"), ct);

        static void AssertPeerArea(WireClient recipient, int before, ushort mover, byte area)
        {
            var frames = recipient.Frames.Skip(before).ToArray();
            Assert.DoesNotContain(frames, frame => frame.Is(0, 0x0018) || frame.Is(0, 0x020E));
            Assert.Contains(frames, frame => frame.Is(0, 0x0017) && frame.Body.Length == 10
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == mover && frame.Body[2] == 1 && frame.Body[3] == area);
        }
    }

    [PvfFact]
    public async Task Live_room_spends_donations_first_and_settles_a_started_upgrade_once()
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
        var firstPrice = await PriceAsync();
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

        byte[] title = "Second round"u8.ToArray();
        byte[] titleRequest = [.. U32((uint)title.Length), .. title];
        var beforeTitle = viewer.Frames.Count();
        await host.SendAsync(0x0250, titleRequest, ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Equal(1, host.Frames.Last(frame => frame.Is(1, 0x0250)).Body[0]);
        Assert.True(Assert.Single(viewer.Frames.Skip(beforeTitle), frame => frame.Is(0, 0x020F)).Body.SequenceEqual(titleRequest));
        Assert.DoesNotContain(onlooker.Frames, frame => frame.Is(0, 0x020F));

        byte[] line = "upgrade-room"u8.ToArray();
        byte[] chat = [48, .. U16(0), .. U32(room), .. U32((uint)line.Length), .. line];
        await viewer.SendAsync(0x0011, chat, ct);
        await FenceAllAsync(ct, viewer, host, onlooker);
        AssertChat(host, viewer.WireUserId);
        AssertChat(viewer, viewer.WireUserId);
        Assert.DoesNotContain(onlooker.Frames, frame => frame.Is(0, 0x000C) && frame.Body[0] == 48);
        await host.SendAsync(0x0011, chat, ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        AssertChat(viewer, host.WireUserId);
        await onlooker.SendAsync(0x0011, chat, ct);
        await viewer.SendAsync(0x0011, [48, .. U16(0), .. U32((uint)room + 1), .. U32((uint)line.Length), .. line], ct);
        await FenceAllAsync(ct, onlooker, viewer, host);
        Assert.Equal(2, host.Frames.Count(frame => frame.Is(0, 0x000C) && frame.Body[0] == 48));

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
        var beforeGift = viewer.Frames.Count();
        await viewer.SendAsync(0x0245, gift, ct);
        await FenceAllAsync(ct, viewer, host, onlooker);
        Assert.Contains(viewer.Frames, frame => frame.Is(1, 0x0245) && frame.Body[0] == 1);
        AssertWalletSlot(beforeGift, 0, 0, 99800);
        AssertWalletSlot(beforeGift, 358, cube, 396);
        await viewer.SendAsync(0x0245, gift, ct, sequence);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal(100000, await GoldAsync(host.WireUserId));
        Assert.Equal(99800, await GoldAsync(viewer.WireUserId));
        var accounts = server.Services.GetRequiredService<IAccountInventoryEntryDomainService>();
        Assert.Equal(400, (await accounts.LoadAsync(hostSession.AccountId, hostSession.CharacterId, ct))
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
        Assert.Equal(100000, await GoldAsync(host.WireUserId));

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
        Assert.Equal(100000 - Math.Max(0, firstPrice.GoldCost - 200), settledGold);
        var hostCubes = 400 - Math.Max(0, firstPrice.MaterialCount - 4);
        Assert.Equal(hostCubes, (await accounts.LoadAsync(hostSession.AccountId, hostSession.CharacterId, ct))
            .VirtualResources.Single(value => value.SlotIndex == 358).Value);
        var balance = Balance(viewer);
        Assert.Equal((Math.Max(0, 200 - firstPrice.GoldCost), Math.Max(0, 4 - firstPrice.MaterialCount)), balance);
        await host.SendAsync(0x0050, reinforce, ct, settleSequence);
        await FenceAllAsync(ct, host, viewer);
        Assert.Equal(settledGold, await GoldAsync(host.WireUserId));
        Assert.Single(viewer.Frames, frame => frame.Is(0, 0x0201));
        Assert.Equal(balance, Balance(viewer));

        var secondPrice = await PriceAsync();
        var extraGold = secondPrice.GoldCost + 10 - balance.Gold;
        var extraCubes = secondPrice.MaterialCount + 2 - balance.Cubes;
        await viewer.SendAsync(0x0245, [2, .. U32(0), .. U32((uint)extraGold), .. U32(cube), .. U32((uint)extraCubes)], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal((secondPrice.GoldCost + 10, secondPrice.MaterialCount + 2), Balance(viewer));
        var hostRecord = hostSession.CharacterId.Value;
        await server.ExecuteSqlAsync($"UPDATE character_stats SET carried_gold = 0 WHERE character_id = {hostRecord}", ct);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var materials = server.Services.GetRequiredService<IMaterialConsumptionDomainService>();
            var consumed = await materials.ConsumeAsync(hostSession,
                [new(A21InventoryLayout.ToBusinessSlot(new GameSlot(InventoryContainerType.Main, 358)), cube, hostCubes)], ct);
            Assert.True(consumed.Success, consumed.Rejection);
            return true;
        }));
        await host.SendAsync(0x024E, [], ct);
        await host.FenceAsync(ct);
        var beforeFunded = host.Frames.Count();
        await host.SendAsync(0x0050, reinforce, ct);
        await FenceAllAsync(ct, host, viewer);
        Assert.Equal(1, Assert.Single(host.Frames.Skip(beforeFunded), frame => frame.Is(1, 0x0050)).Body[0]);
        Assert.Equal(0, await GoldAsync(host.WireUserId));
        Assert.Equal((10, 2), Balance(viewer));

        await viewer.SendAsync(0x0244, [], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Contains(host.Frames, frame => frame.Is(0, 0x020C));
        await viewer.SendAsync(0x0243, [.. U16(room), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        await host.SendAsync(0x024E, [], ct);
        await host.FenceAsync(ct);
        var beforeClose = viewer.Frames.Count();
        await host.SendAsync(0x0242, [], ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Collection(viewer.Frames.Skip(beforeClose).Where(frame => frame.Is(0, 0x020E) || frame.Is(0, 0x020C)),
            closed => Assert.True(closed.Is(0, 0x020E)),
            left => Assert.True(left.Is(0, 0x020C)));
        Assert.Contains(onlooker.Frames, frame => frame.Is(0, 0x020E));
        var beforeDelayed = host.Frames.Count();
        await host.SendAsync(0x0050, reinforce, ct);
        await host.FenceAsync(ct);
        var delayed = Assert.Single(host.Frames.Skip(beforeDelayed), frame => frame.Is(1, 0x0050));
        Assert.Equal<byte>([0, 4], delayed.Body.ToArray());
        Assert.Equal(0, await GoldAsync(host.WireUserId));

        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer);
        var reopened = BinaryPrimitives.ReadUInt16LittleEndian(viewer.Frames.Last(frame => frame.Is(0, 0x020D)).Body);
        Assert.NotEqual(room, reopened);
        await viewer.SendAsync(0x0243, [.. U16(reopened), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal((0, 0), Balance(viewer));
        var remainingCubes = 396 - extraCubes;
        var beforeFinalGift = viewer.Frames.Count();
        await viewer.SendAsync(0x0245, [1, .. U32(cube), .. U32((uint)remainingCubes)], ct);
        await FenceAllAsync(ct, viewer, host);
        Assert.Equal((0, remainingCubes), Balance(viewer));
        AssertWalletSlot(beforeFinalGift, 358, -1, 0);

        var beforeMove = viewer.Frames.Count();
        await host.SendAsync(0x0024, Convert.FromHexString("01003E07FF00050100000000000000"), ct);
        await FenceAllAsync(ct, host, viewer, onlooker);
        Assert.Collection(viewer.Frames.Skip(beforeMove)
                .Where(frame => frame.Is(0, 0x020E) || frame.Is(0, 0x020C) || frame.Is(0, 0x0017)),
            closed => Assert.True(closed.Is(0, 0x020E)),
            left => Assert.True(left.Is(0, 0x020C)),
            moved => Assert.True(moved.Is(0, 0x0017)));

        await host.MoveToSharedAreaAsync(ct);
        await host.SendAsync(0x0241, [10, 0, 20, 0], ct);
        await FenceAllAsync(ct, host, viewer);
        var disconnectRoom = BinaryPrimitives.ReadUInt16LittleEndian(viewer.Frames.Last(frame => frame.Is(0, 0x020D)).Body);
        await viewer.SendAsync(0x0243, [.. U16(disconnectRoom), .. U16(host.WireUserId)], ct);
        await FenceAllAsync(ct, viewer, host);
        var beforeDisconnect = viewer.Frames.Count();
        host.Dispose();
        await viewer.ReadUntilAsync(frame => frame.Is(0, 0x020E)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == disconnectRoom, ct);
        await onlooker.ReadUntilAsync(frame => frame.Is(0, 0x020E)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == disconnectRoom, ct);
        await viewer.ReadUntilAsync(frame => frame.Is(0, 0x0006)
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body) == host.WireUserId, ct);
        Assert.Collection(viewer.Frames.Skip(beforeDisconnect)
                .Where(frame => frame.Is(0, 0x020E) || frame.Is(0, 0x020C) || frame.Is(0, 0x0006)),
            closed => Assert.True(closed.Is(0, 0x020E)),
            left => Assert.True(left.Is(0, 0x020C)),
            despawn => Assert.True(despawn.Is(0, 0x0006)));
        Assert.Equal(99800 - extraGold, await GoldAsync(viewer.WireUserId));
        Assert.DoesNotContain((await accounts.LoadAsync(viewerSession.AccountId, viewerSession.CharacterId, ct))
            .VirtualResources, value => value.SlotIndex == 358);

        Task<IEquipmentReinforcementRule> PriceAsync() => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, async () =>
            {
                var inventory = server.Services.GetRequiredService<IBusinessInventorySlotDomainService>();
                var container = inventory.Get(hostSession.CharacterId, equippedSlot).Container;
                var equipment = (await container.GetAsync(equippedSlot.Index, ct))!;
                var rules = server.Services.GetRequiredService<IEquipmentUpgradeRuleService>();
                return (await rules.QuoteReinforcementAsync(equipment.Snapshot, ct)).Rule!;
            }));

        static (int Gold, int Cubes) Balance(WireClient recipient)
        {
            var body = recipient.Frames.Last(frame => frame.Is(0, 0x0205)).Body;
            return (BinaryPrimitives.ReadInt32LittleEndian(body[7..]), BinaryPrimitives.ReadInt32LittleEndian(body[15..]));
        }

        void AssertWalletSlot(int since, ushort index, int itemId, int value)
        {
            var update = Assert.Single(viewer.Frames.Skip(since), frame => frame.Is(0, 0x000E)
                && frame.Body.Length >= 13 && frame.Body[0] == (byte)InventoryContainerType.Main
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[1..]) == 1
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[3..]) == index);
            Assert.Equal(itemId, BinaryPrimitives.ReadInt32LittleEndian(update.Body[5..]));
            Assert.Equal(value, BinaryPrimitives.ReadInt32LittleEndian(update.Body[9..]));
        }

        void AssertChat(WireClient recipient, ushort sender) =>
            Assert.Contains(recipient.Frames, frame => frame.Is(0, 0x000C)
                && frame.Body.SequenceEqual((byte[])[48, .. U16(sender), 0, .. U32((uint)line.Length), .. line]));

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
