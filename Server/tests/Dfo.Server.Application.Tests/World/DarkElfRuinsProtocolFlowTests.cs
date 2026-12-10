using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class DarkElfRuinsProtocolFlowTests
{
    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_players_clear_the_real_guardian_maze_and_claim_only_their_own_rewards(bool bypass)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var fixture = new ShopFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton(new DarkElfRuinsOptions(100));
            services.AddSingleton<ISelectedCharacterCurrentViewDomainService, EntryFailureProbe.CompleteView>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, Dfo.Server.Application.Characters.CharacterSkillPointDomainService>();
        });
        // Sunday before the game-day switch to Monday. The route spans the month boundary too.
        var entryAt = new DateTimeOffset(2027, 2, 1, 5, 59, 0, TimeSpan.FromHours(8));
        fixture.Clock.Advance(entryAt - fixture.Clock.GetUtcNow());
        fixture.SetLevel(65);
        var services = fixture.Services;
        var leader = fixture.Session;
        var scope = services.GetRequiredService<DomainTransactionScope>();
        var store = services.GetRequiredService<IDarkElfRuinsDomainStore>();
        var rules = services.GetRequiredService<IDarkElfRuinsRuleService>();
        var entry = await rules.EntryAsync(5008, DayOfWeek.Sunday, default);
        var fee = Assert.Single(entry.Dungeon.RequiredItems);
        SelectedSessionIdentity peer = null!;
        NetworkConnectionContext peerConnection = null!;
        await TestGameplay.RunAsync(services, async () =>
        {
            peer = await BossTowerDomainServiceTests.AddMember(fixture, tickets: 0);
            Assert.True(services.GetRequiredService<IOnlineUserQueryDomainService>().TryGetByConnection(peer.ConnectionId, out var user));
            peerConnection = user!.Connection;
            fixture.Sender.Outbound.Connections.Add(peerConnection);
            var runtime = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
            runtime.Begin(peer, new CharacterPositionState(0, 0, 0, 0, 0), 100);
            var leaderArea = services.GetRequiredService<ITownAreaDomainService>().Find(leader.CharacterId)!;
            services.GetRequiredService<ITownAreaDomainService>()
                .Enter(new TownAreaMember(peer, leaderArea.Area, leaderArea.Position, leaderArea.SharesTownPresence));
            var parties = services.GetRequiredService<IPartyService>();
            PartyCharacterSnapshot Member(SelectedSessionIdentity member) =>
                new(member.AccountId, member.CharacterId, member.WireUserId, new(1, 0, 0));
            Assert.True(parties.RequestInvite(Member(leader), Member(peer), new(0, 0, 0, 0)).Succeeded);
            Assert.True(parties.AcceptInvite(Member(peer), Member(leader)).Succeeded);
            fixture.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(1,2656,1),(3,2656,1)");
            await using var tx = scope.Begin();
            var before = new DarkElfRuinsProgress(3, 7, new(2027, 1, 31), 0, new(2027, 1, 1), 24, 0, 1);
            Assert.True(await store.CompareExchangeAsync(leader.CharacterId, new(), before, default));
            Assert.True(await store.CompareExchangeAsync(peer.CharacterId, new(), before with { Clears = 2 }, default));
            await services.GetRequiredService<IItemGrantDomainService>()
                .GrantAllPersistentAsync(leader.CharacterId, fee.ItemId, fee.Count, default);
            await tx.CommitAsync(default);
        });
        services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        services.GetRequiredService<IExtraDropRuleService>().Initialize();
        services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        services.GetRequiredService<IWorldDropRuleService>().Initialize();

        var runs = services.DungeonRuns();
        var input = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(input, entry.Directory.DungeonId);
        await Send(fixture.Connection, 0x000F, [0, 0]);
        Assert.Equal(2, LastFrame(peerConnection, 0, 0x02FB)[15]);
        await Send(fixture.Connection, 0x0010, input);
        Assert.Null(runs.Find(leader.CharacterId));
        Assert.Equal(0, LastFrame(fixture.Connection, 1, 0x0010)[15]);
        Assert.Equal(fee.Count, await FeeBalance(leader));
        await TestGameplay.RunAsync(services, async () =>
        {
            await using var tx = scope.Begin();
            await services.GetRequiredService<IItemGrantDomainService>()
                .GrantAllPersistentAsync(peer.CharacterId, fee.ItemId, fee.Count, default);
            await tx.CommitAsync(default);
        });
        // Reopen selection after a refused attempt as a client can do from the gate.
        await Send(fixture.Connection, 0x000F, [0, 0]);
        await Send(fixture.Connection, 0x0010, input);
        var run = Assert.IsType<DungeonRunState>(runs.Find(leader.CharacterId));
        Assert.True(Assert.IsType<DungeonRunMode.DarkElfRuins>(run.Layout.Mode).Plan.Guardian);
        var warp = Assert.Single(run.Layout.Warps);
        Assert.Equal(run.RunId, runs.Find(peer.CharacterId)!.RunId);
        Assert.Equal(0, await FeeBalance(leader));
        Assert.Equal(0, await FeeBalance(peer));
        await FinishLoading();
        Assert.Equal(run.Layout.StartCell, run.CurrentCell);
        await Send(peerConnection, 0x032D, []);
        Assert.Null(await store.RewardAsync(peer.CharacterId, run.RunId.Value, default));

        // All guardian variants for this dungeon have a straight corridor and one shortcut.
        while (true)
        {
            var current = runs.Find(leader.CharacterId)!;
            Assert.Equal(current.CurrentCell, runs.Find(peer.CharacterId)!.CurrentCell);
            if (current.IsBossRoom) fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            foreach (var actor in current.CurrentCellState.Actors.Where(actor => actor.BlocksClear && !actor.IsDead))
            {
                var death = new byte[62];
                BinaryPrimitives.WriteUInt32LittleEndian(death, actor.Sequence);
                BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), leader.WireUserId);
                await Send(fixture.Connection, 0x0027, death);
                Assert.True(runs.Find(leader.CharacterId)!.CurrentCellState.FindActor(actor.Sequence)!.IsDead,
                    $"Actor {actor.Actor.Code} in {current.CurrentCell} could not be killed.");
            }
            Assert.True(runs.Find(leader.CharacterId)!.CurrentCellState.IsCleared);
            if (current.IsBossRoom) break;
            var destination = bypass && current.CurrentCell == warp.Key
                ? warp.Value : new(checked((byte)(current.CurrentCell.X + 1)), current.CurrentCell.Y);
            var move = new byte[10];
            move[0] = checked((byte)destination.X);
            move[1] = checked((byte)destination.Y);
            await Send(fixture.Connection, 0x002D, move);
            Assert.Equal(destination, runs.Find(leader.CharacterId)!.CurrentCell);
            await FinishLoading();
        }

        Assert.Equal(!bypass, runs.Find(leader.CharacterId)!.Kills.Any(kill => rules.IsGuardian(kill.MonsterCode)));
        Assert.Equal(4, (await store.ReadAsync(leader.CharacterId, default)).License);
        Assert.Equal(3, (await store.ReadAsync(peer.CharacterId, default)).Clears);
        var dailyCount = entry.DailyReward.Count * (bypass ? 1 : 2);
        foreach (var (session, connection) in new[] { (leader, fixture.Connection), (peer, peerConnection) })
        {
            Assert.Equal(1, LastFrame(connection, 0, 0x0073)[15]);
            Assert.NotEmpty(LastFrame(connection, 0, 0x001F));
            await Send(connection, 0x032C, new byte[5]);
            var result = LastFrame(connection, 0, 0x02F9);
            Assert.Equal(bypass ? 0 : 1, result[15]);
            Assert.Equal(dailyCount, BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(24)));
            await Send(connection, 0x032C, new byte[5]);
            Assert.Equal(1, LastFrame(connection, 1, 0x032C)[15]);
            await Send(connection, 0x032D, []);
            await Send(connection, 0x032D, []);
            Assert.Equal(1, LastFrame(connection, 1, 0x032D)[15]);
            Assert.True((await store.RewardAsync(session.CharacterId, run.RunId.Value, default))!.Claimed);
            Assert.Equal(dailyCount, await CarriedCount(session, entry.DailyReward.ItemId));
        }
        await Send(fixture.Connection, 0x0048, [2, 2]);
        await Send(fixture.Connection, 0x0048, [1, 2]);
        Assert.Null(runs.Find(leader.CharacterId));
        Assert.Null(runs.Find(peer.CharacterId));
        await Send(fixture.Connection, 0x000F, [0, 0]);
        Assert.Equal((byte)DayOfWeek.Monday, LastFrame(fixture.Connection, 0, 0x02F8)[15]);
        Assert.Equal(2, LastFrame(fixture.Connection, 0, 0x02FB)[15]);
        Assert.Equal(2, LastFrame(peerConnection, 0, 0x02FB)[15]);

        ValueTask Send(NetworkConnectionContext connection, ushort type, byte[] body) =>
            EffectRequestTransport.SendRaw(fixture, connection, new(1, type, 0, EffectRequestTransport.FreshSequence(connection)), body);
        async Task FinishLoading()
        {
            await Send(fixture.Connection, 0x0025, new byte[8]);
            await Send(peerConnection, 0x0025, new byte[8]);
        }
        byte[] LastFrame(NetworkConnectionContext connection, byte selector, ushort type)
        {
            var outbound = fixture.Sender.Outbound;
            var frames = outbound.Entries.Where(entry => entry.Connection == connection).SelectMany(outbound.FramesOf).ToArray();
            var match = frames.LastOrDefault(frame => frame[0] == selector && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type);
            Assert.True(match is not null, $"Missing {selector}:{type:X4} to {connection.ConnectionId}. Sent: " +
                string.Join(", ", frames.Select(frame => $"{frame[0]}:{BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)):X4}")));
            return match;
        }
        async Task<int> CarriedCount(SelectedSessionIdentity session, int itemId) =>
            (await services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
                .FindCarriedItemsAsync(session.CharacterId, itemId, default))?.Sum(item => item.Count) ?? 0;
        async Task<int> FeeBalance(SelectedSessionIdentity session) =>
            await CarriedCount(session, fee.ItemId) + fixture.SharedCount(fee.ItemId, session.AccountId.Value);
    }
}
