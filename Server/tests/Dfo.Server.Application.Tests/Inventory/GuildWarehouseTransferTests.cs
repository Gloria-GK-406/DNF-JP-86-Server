using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GuildWarehouse;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

[Trait("Category", "Unit")]
public sealed class GuildWarehouseTransferTests
{
    private const int Item = 2000;
    private const int BagSlot = 65;

    [Fact]
    public async Task Transfer_refusal_and_audit_failure_leave_assets_unchanged_and_retry_moves_once()
    {
        using var fixture = new ShopFixture(services => services.AddSingleton(
            TestRequired.Absent<IMailItemRuleService>((method, _) => method.Name == nameof(IMailItemRuleService.CanSendAsync)
                ? ValueTask.FromResult(new MailItemSendDecision(MailItemSendRefusal.None)) : null)));
        fixture.Sql("""
            INSERT INTO accounts(account_id,m_id) VALUES(3,'guild-peer');
            INSERT INTO characters(character_id,account_id,name) VALUES(3,3,'guild peer');
            INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(1,'test guild','test guild','',0);
            INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at) VALUES(1,1,1,0),(3,1,0,0);
            INSERT INTO guild_warehouse VALUES(1,8);
            """);
        await fixture.Seed(BagSlot, Item, 7);
        TestGameplay.Run(fixture.Services, () => StandInHall(fixture.Session));
        var peer = Connect("guild-peer", 3, 3);
        var bus = fixture.Services.GetRequiredService<ICommandBus>();

        Assert.False(await Transfer(fixture.Connection, deposit: true, count: 8, sequence: 1));
        Assert.Equal(GuildWarehouseFailure.InvalidCount, Assert.IsType<GuildWarehouseTransferReply>(
            Assert.Single(fixture.Sender.Messages)).Failure);
        AssertAssets(7, 0, 0);

        fixture.Sql("""
            CREATE TRIGGER fault_warehouse_audit BEFORE INSERT ON guild_warehouse_history
            WHEN (SELECT item_count FROM guild_warehouse_items WHERE guild_id=1 AND slot_index=0)=3
            BEGIN SELECT RAISE(ABORT,'audit after custody write'); END;
            """);
        var entriesBeforeFault = fixture.Sender.Outbound.Entries.Count;
        var fault = await Assert.ThrowsAsync<SqliteException>(() => Transfer(fixture.Connection,
            deposit: true, count: 3, sequence: 2).AsTask());
        Assert.Contains("audit after custody write", fault.Message);
        AssertAssets(7, 0, 0);
        var failedDelivery = Assert.Single(fixture.Sender.Outbound.Entries.Skip(entriesBeforeFault));
        Assert.True(failedDelivery.IsClose);
        Assert.Same(fixture.Connection, failedDelivery.Connection);

        fixture.Sql("DROP TRIGGER fault_warehouse_audit;");
        var retry = Connect("guild-retry", 1, 1);
        var entriesBeforeRetry = fixture.Sender.Outbound.Entries.Count;
        Assert.True(await Transfer(retry, deposit: true, count: 3, sequence: 1));
        AssertAssets(4, 3, 1);
        var delivered = fixture.Sender.Outbound.Entries.Skip(entriesBeforeRetry).ToArray();
        Assert.Single(delivered.SelectMany(entry => entry.Messages).OfType<GuildWarehouseTransferReply>(),
            reply => reply.Failure == GuildWarehouseFailure.None);
        Assert.Contains(delivered, entry => entry.Connection == retry && entry.Messages.OfType<GuildWarehouseCapacityChanged>().Any());
        Assert.Contains(delivered, entry => entry.Connection == peer && entry.Messages.OfType<GuildWarehouseCapacityChanged>().Any());

        Assert.True(await Transfer(retry, deposit: false, count: 3, sequence: 2));
        AssertAssets(7, 0, 2);
        Assert.False(await Transfer(retry, deposit: false, count: 3, sequence: 3));
        AssertAssets(7, 0, 2);

        void AssertAssets(int bag, int custody, int history)
        {
            Assert.Equal(bag, fixture.Count(Item));
            Assert.Equal(custody, fixture.Scalar("SELECT COALESCE(SUM(item_count),0) FROM guild_warehouse_items"));
            Assert.Equal(history, fixture.Scalar("SELECT COUNT(*) FROM guild_warehouse_history"));
        }

        ValueTask<bool> Transfer(NetworkConnectionContext connection, bool deposit, int count, ushort sequence)
        {
            var type = deposit ? ClientMessageType.GameGuildWarehouseDeposit : ClientMessageType.GameGuildWarehouseWithdraw;
            var metadata = new GameMessageMetadata(1, (ushort)((uint)type & 0xFFFF), 0, sequence);
            var input = new GuildWarehouseTransferRequest(metadata, deposit, (byte)InventoryContainerType.Main,
                BagSlot, 0, Item, count, true);
            return bus.SendAsync(new GameGuildWarehouseTransferCommand(new(connection), input));
        }

        NetworkConnectionContext Connect(string id, int account, int character)
        {
            var connection = new NetworkConnectionContext(new(id), NetworkEndpointKind.Game, 10011);
            fixture.Sender.Outbound.Connections.Add(connection);
            TestGameplay.Run(fixture.Services, () =>
            {
                var users = fixture.Services.GetRequiredService<OnlineStateRegistry>();
                var user = users.RegisterConnection(connection).OnlineUserId;
                users.Authenticate(user, new(account));
                var session = SelectedSessionIdentity.Create(new(account), new(character), connection.ConnectionId,
                    users.GetRequiredUser(user).Generation, connection.ListenerPort);
                var sessions = fixture.Services.GetRequiredService<ISelectedSessionDomainService>();
                sessions.Select(session);
                sessions.EnterWorld(session);
                StandInHall(session);
            });
            return connection;
        }

        void StandInHall(SelectedSessionIdentity session) =>
            fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(session,
                new TownAreaKey(1, GuildHallTown.TownId, GuildHallTown.InitialAreaId, 1),
                new(GuildHallTown.TownId, GuildHallTown.InitialAreaId, 0, 0, 0), true, 100);
    }
}
