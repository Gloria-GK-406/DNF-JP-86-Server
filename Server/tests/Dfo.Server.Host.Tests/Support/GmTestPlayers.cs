using System.Text;
using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests;

internal static class GmTestPlayers
{
    internal static async Task<OnlineUserSnapshot> ConnectAsync(GmTestHost host, int accountId, int port)
    {
        const string password = "isolated-player-password";
        var credentials = host.Services.GetRequiredService<IPasswordCredentialRuleService>();
        await host.ExecuteAsync($"UPDATE accounts SET password_hash='{credentials.Hash(password)}' WHERE account_id={accountId};");
        var online = host.Services.GetRequiredService<IOnlineUserDomainService>();
        var user = TestGameplay.Run(host.Services, () =>
            online.RegisterConnection(new(new("fixture-connection-" + Guid.NewGuid().ToString("N")), NetworkEndpointKind.Game, port))
        );
        using var scope = host.Services.CreateScope();
        var ticket = await TestCredentials.LoginAsync(scope.ServiceProvider, $"player{accountId:D2}", password, default);
        Assert.NotNull(ticket.Ticket);
        var result = await TestGameplay.RunAsync(host.Services, async () =>
        {
            await using var transaction = host.Services.GetRequiredService<DomainTransactionScope>().Begin();
            var account = await host.Services.GetRequiredService<IGameLoginAuthenticationDomainService>()
                .AuthenticateSessionAsync(user.OnlineUserId, ticket.MId!, ticket.Ticket!, default);
            await transaction.CommitAsync(default);
            return account;
        });
        Assert.Equal(new AccountId(accountId), result);
        return TestGameplay.Run(host.Services, () =>
            online.GetRequired(user.OnlineUserId)
        );
    }

    internal static SelectedSessionIdentity Publish(GmTestHost host, OnlineUserSnapshot user, int account, int character, int port)
    {
        return TestGameplay.Run(host.Services, () =>
        {
            var session = SelectedSessionIdentity.Create(new(account), new(character), user.Connection.ConnectionId, user.Generation, port);
            host.Services.GetRequiredService<ISelectedSessionDomainService>().Select(session);
            host.Services.GetRequiredService<ISelectedSessionDomainService>().EnsureInWorld(session);
            host.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(session, new TownAreaKey(11, 3, 4), new(3, 4, 100, 200, 2), true, 100);
            return session;
        });
    }

    internal static void Cleanup(GmTestHost host, SelectedSessionIdentity session)
    {
        TestGameplay.Run(host.Services, () =>
        {
            host.Services.GetRequiredService<ISelectedSessionDomainService>().ReleaseExact(session);
            host.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().EndExact(session);
        });
    }

    internal static async Task SeedAsync(GmTestHost host)
    {
        var maximumExperience = host.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().MaximumExperience;
        var sql = new StringBuilder();
        for (var id = 1; id <= 45; id++)
        {
            sql.Append($"INSERT INTO accounts(account_id,m_id,password_hash,cera,token_cera,happy_token_cera,last_login_ip) VALUES({id},'player{id:D2}','secret-player',{(id == 45 ? int.MaxValue : id)},0,12,'192.0.2.1');");
            if (id < 45)
                sql.Append($"INSERT INTO characters(character_id,account_id,name,name_bytes,job,grow_type,level,exp,town_id,area_id,pos_x,pos_y,direction) VALUES({id},{id},'wrong-name',X'{Convert.ToHexString(Encoding.UTF8.GetBytes($"角色{id:D2}"))}',1,2,86,{maximumExperience},1,2,10,20,5);");
        }
        sql.Append("INSERT INTO characters(character_id,account_id,name,name_bytes,delete_flag,slot_index) VALUES(46,1,'wrong-name',X'E4B8ADE69687255F27203C623E',1,3),(47,1,'fallback-forbidden',NULL,0,1),(48,1,'fallback-forbidden',X'FFFE',0,2);");
        await host.ExecuteAsync(sql.ToString());
    }
}
