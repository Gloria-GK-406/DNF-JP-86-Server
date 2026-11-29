using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Data.Characters;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class CharacterRenameWireTests
{
    private const ushort Rename = 0x0087;
    private const ushort ActivateCard = 0x01FE;
    private const int Card = 2660698;
    private const int MallCard = 2682290;

    [PvfFact]
    public async Task Activation_debits_once_and_the_rename_survives_rejections_and_reconnect()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        await host.ExecuteSqlAsync(
            "INSERT INTO initialization_settings(kind,revision,input,updated_at,updated_by) VALUES('character',1," +
            $"'{{\"Level\":30,\"PersonalCargoLevel\":8,\"Items\":[{{\"ItemId\":{Card},\"Count\":3}}]}}',0,'CharacterRenameWireTests');", ct);
        var (memberId, ticket) = await host.RegisterAndIssueTicketAsync("rename-test", ct);
        using var tcp = new TcpClient { NoDelay = true };
        await tcp.ConnectAsync(IPAddress.Loopback, host.GamePort, ct);
        using var player = new WireClient("renaming player", tcp);
        await player.LoginAsync(memberId, ticket, ct);
        await player.CreateCharacterAsync("NameBefore", ct);
        await player.CreateCharacterAsync("TakenName", ct);
        var id = Scalar<long>(host, "SELECT character_id FROM characters WHERE name='NameBefore'");
        // The client still selects and renames roster position zero when stored slots begin at two.
        await host.ExecuteSqlAsync("UPDATE characters SET slot_index=slot_index+2;", ct);

        await player.SelectCharacterAsync(ct);
        var slot = Scalar<long>(host, CardSql("slot_index", id));
        var ordinaryUse = new byte[11];
        BinaryPrimitives.WriteUInt16LittleEndian(ordinaryUse, checked((ushort)slot));
        BinaryPrimitives.WriteInt32LittleEndian(ordinaryUse.AsSpan(7), Card);
        await player.SendAsync(0x002C, ordinaryUse, ct);
        var refused = await player.ReadUntilAsync(frame => frame.Is(1, 0x002C), ct);
        Assert.Equal(0, refused.Body[0]);
        Assert.Equal(3, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal([0, 2], await SubmitAsync(player, "NameBefore", "NameAfter", ct));
        await player.SendAsync(ActivateCard, [0, 0], ct);
        Assert.Equal([0, 1], (await player.ReadUntilAsync(frame => frame.Is(1, ActivateCard), ct)).Body.ToArray());
        await player.SendAsync(ActivateCard, BitConverter.GetBytes(checked((ushort)slot)), ct);
        using (var answerTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            answerTimeout.CancelAfter(TimeSpan.FromSeconds(5));
            var activated = await player.ReadUntilAsync(frame => frame.Is(1, ActivateCard), answerTimeout.Token);
            Assert.Equal([1], activated.Body.ToArray());
        }
        Assert.Equal(2, Scalar<long>(host, CardSql("count", id)));
        await AssertCardDeltaAsync(player, slot, Card, 2, ct);
        using (var returnTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            returnTimeout.CancelAfter(TimeSpan.FromSeconds(4));
            AssertFlags(await ReadReturnedRosterAsync(player, returnTimeout.Token), "NameBefore", 1, 1);
        }
        await player.SendAsync(ActivateCard, BitConverter.GetBytes(checked((ushort)slot)), ct);
        Assert.Equal([0, 1], (await player.ReadUntilAsync(frame => frame.Is(1, ActivateCard), ct)).Body.ToArray());
        Assert.Equal(2, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal([0, 0x18], await SubmitAsync(player, "NameBefore", "TakenName", ct));
        Assert.Equal([0, 1], await SubmitAsync(player, "NameBefore", "OverlyLongName", ct));
        Assert.Equal([0, 1], await SubmitAsync(player, "NameBefore", "", ct));
        Assert.Equal([0, 2], await SubmitAsync(player, "TakenName", "NameAfter", ct));
        Assert.Equal(2, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal("NameBefore", Scalar<string>(host, $"SELECT name FROM characters WHERE character_id={id}"));

        Assert.Equal([1], await SubmitAsync(player, "NameBefore", "NameAfter", ct));
        var firstRename = player.LastOutboundSequence;
        Assert.Equal(2, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal("NameAfter", Scalar<string>(host, $"SELECT name FROM characters WHERE character_id={id}"));
        Assert.Equal([0, 2], await SubmitAsync(player, "NameBefore", "NameAgain", ct));
        Assert.Equal(2, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal(id, Scalar<long>(host, "SELECT character_id FROM characters WHERE name='NameAfter'"));

        // Restore the old name and activate another card. The old request is once again
        // payable and its old name matches, but its original frame sequence is stale.
        await ActivateAndReturnAsync(1);
        Assert.Equal([1], await SubmitAsync(player, "NameAfter", "NameBefore", ct));
        await ActivateAndReturnAsync(0);
        var seen = player.Frames.Count();
        await player.SendAsync(Rename, [0, .. WireClient.DStrings("NameBefore", "NameAfter"), 4], ct, firstRename);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(seen), frame => frame.Is(1, Rename));
        Assert.Equal("NameBefore", Scalar<string>(host, $"SELECT name FROM characters WHERE character_id={id}"));
        Assert.Equal(0, Scalar<long>(host, $"SELECT count(*) FROM ({CardSql("count", id)})"));

        await player.SendAsync(3, [], ct);
        await player.ReadUntilAsync(frame => frame.Is(1, 3), ct);
        using var relogged = await ConnectAsync(host, "rename-test", create: false, ct);
        AssertFlags(await ReadRosterAsync(relogged, ct), "NameBefore", 1, 1);
        Assert.Equal([1], await SubmitAsync(relogged, "NameBefore", "NameAfter", ct));
        AssertFlags(await ReadRosterAsync(relogged, ct), "NameAfter", 0, 0);

        async Task ActivateAndReturnAsync(int remaining)
        {
            await player.SelectCharacterAsync(ct);
            await player.SendAsync(ActivateCard, BitConverter.GetBytes(checked((ushort)slot)), ct);
            Assert.Equal([1], (await player.ReadUntilAsync(frame => frame.Is(1, ActivateCard), ct)).Body.ToArray());
            await AssertCardDeltaAsync(player, slot, remaining == 0 ? -1 : Card, remaining, ct);
            _ = await ReadReturnedRosterAsync(player, ct);
        }
    }

    [PvfFact]
    public async Task A_failed_ordinary_card_debit_rolls_back_the_pending_rename()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        await host.ExecuteSqlAsync(
            "INSERT INTO initialization_settings(kind,revision,input,updated_at,updated_by) VALUES('character',1," +
            $"'{{\"Level\":30,\"PersonalCargoLevel\":8,\"Items\":[{{\"ItemId\":{Card},\"Count\":1}}]}}',0,'CharacterRenameWireTests');", ct);
        using var player = await ConnectAsync(host, "activation-failure", create: true, ct);
        await player.CreateCharacterAsync("NameBefore", ct);
        await player.SelectCharacterAsync(ct);
        var id = Scalar<long>(host, "SELECT character_id FROM characters WHERE name='NameBefore'");
        var slot = Scalar<long>(host, CardSql("slot_index", id));
        await host.ExecuteSqlAsync($"""
            CREATE TRIGGER refuse_rename_debit BEFORE DELETE ON item_slots
            WHEN old.owner_scope='character' AND old.owner_id={id} AND old.list_type=0 AND old.slot_index={slot}
            BEGIN SELECT RAISE(ABORT, 'test debit failure'); END;
            """, ct);

        await player.SendAsync(ActivateCard, BitConverter.GetBytes(checked((ushort)slot)), ct);
        await player.ReadUntilClosedAsync(ct);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(1, ActivateCard) && frame.Body[0] == 1);
        Assert.Equal(1, Scalar<long>(host, CardSql("count", id)));
        Assert.Equal(0, Scalar<long>(host, $"SELECT count(*) FROM character_rename_pending WHERE character_id={id}"));

        await host.ExecuteSqlAsync("DROP TRIGGER refuse_rename_debit;", ct);
        using var relogged = await ConnectAsync(host, "activation-failure", create: false, ct);
        AssertFlags(await ReadRosterAsync(relogged, ct), "NameBefore", 0, 0);
        await relogged.SelectCharacterAsync(ct);
        await relogged.SendAsync(ActivateCard, BitConverter.GetBytes(checked((ushort)slot)), ct);
        Assert.Equal([1], (await relogged.ReadUntilAsync(frame => frame.Is(1, ActivateCard), ct)).Body.ToArray());
        await AssertCardDeltaAsync(relogged, slot, -1, 0, ct);
        AssertFlags(await ReadReturnedRosterAsync(relogged, ct), "NameBefore", 1, 1);
    }

    [PvfFact]
    public async Task Mall_cards_racing_for_one_name_spend_once_and_keep_id_relations_after_login()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        await host.ExecuteSqlAsync("""
            INSERT INTO initialization_settings(kind,revision,input,updated_at,updated_by) VALUES('character',1,
                '{"Level":30,"PersonalCargoLevel":8,"Items":[]}',0,'CharacterRenameWireTests');
            """, ct);
        using var first = await ConnectAsync(host, "rename-first", create: true, ct);
        using var second = await ConnectAsync(host, "rename-second", create: true, ct);
        await first.CreateCharacterAsync("FirstName", ct);
        await second.CreateCharacterAsync("SecondName", ct);
        var firstId = Scalar<long>(host, "SELECT character_id FROM characters WHERE name='FirstName'");
        var secondId = Scalar<long>(host, "SELECT character_id FROM characters WHERE name='SecondName'");
        await host.ExecuteSqlAsync("UPDATE accounts SET cera=20000;", ct);
        await first.SelectCharacterAsync(ct);
        await second.SelectCharacterAsync(ct);
        Assert.Equal(1, await BuyMallCardAsync(first, ct));
        Assert.Equal(1, await BuyMallCardAsync(second, ct));
        Assert.Equal(0, await BuyMallCardAsync(first, ct));
        Assert.Equal(11200, Scalar<long>(host, $"SELECT a.cera FROM accounts a JOIN characters c USING(account_id) WHERE c.character_id={firstId}"));
        Assert.Equal(30, Scalar<long>(host, $"SELECT level FROM characters WHERE character_id={firstId}"));
        Assert.Equal(1, Scalar<long>(host, CardSql("count", firstId, MallCard)));
        AssertFlags(await ReturnAsync(first, ct), "FirstName", 1, 1);
        AssertFlags(await ReturnAsync(second, ct), "SecondName", 1, 1);

        await host.ExecuteSqlAsync(
            $"INSERT INTO character_relations(owner_id,target_id,kind,created_at) VALUES({firstId},{secondId},1,1),({secondId},{firstId},1,1);", ct);
        await host.ExecuteSqlAsync($"""
            INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(1,'Test Guild','test guild','',1);
            INSERT INTO guild_members(guild_id,character_id,is_leader,joined_at) VALUES(1,{firstId},1,1),(1,{secondId},0,1);
            """, ct);
        var answers = await Task.WhenAll(SubmitAsync(first, "FirstName", "SharedName", ct),
            SubmitAsync(second, "SecondName", "SharedName", ct));
        Assert.Single(answers, answer => answer.SequenceEqual(new byte[] { 1 }));
        Assert.Single(answers, answer => answer.SequenceEqual(new byte[] { 0, 0x18 }));
        var firstWon = answers[0][0] == 1;
        var winner = firstWon ? firstId : secondId;
        var loser = firstWon ? secondId : firstId;
        var oldName = firstWon ? "FirstName" : "SecondName";
        Assert.Equal(winner, Scalar<long>(host, "SELECT character_id FROM characters WHERE name='SharedName'"));
        Assert.Equal(0, Scalar<long>(host, $"SELECT count(*) FROM ({CardSql("count", winner, MallCard)})"));
        Assert.Equal(1, Scalar<long>(host, CardSql("count", loser, MallCard)));

        var observer = new CharacterId(checked((int)loser));
        var renamed = new CharacterId(checked((int)winner));
        var relation = host.Services.GetRequiredService<ICharacterRelationQueryDomainService>();
        Assert.True(await relation.ExistsAsync(observer, renamed, CharacterRelationKind.Friend, ct));
        var identities = host.Services.GetRequiredService<ICharacterIdentityQueryDomainService>();
        Assert.Equal("SharedName", Encoding.UTF8.GetString((await identities.ReadAsync([renamed], ct))[renamed].Name));
        var guilds = host.Services.GetRequiredService<IGuildMembershipQueryDomainService>();
        var members = await guilds.ReadRosterEntriesAsync(observer, ct);
        Assert.Equal("SharedName", Encoding.UTF8.GetString(Assert.Single(members, m => m.Membership.Character == renamed).Name));

        var winningClient = firstWon ? first : second;
        await winningClient.SendAsync(3, [], ct);
        await winningClient.ReadUntilAsync(frame => frame.Is(1, 3), ct);
        using var relogged = await ConnectAsync(host, firstWon ? "rename-first" : "rename-second", create: false, ct);
        AssertFlags(await ReadRosterAsync(relogged, ct), "SharedName", 0, 0);
        await relogged.SelectCharacterAsync(ct);
        Assert.Equal(winner, relogged.WireUserId);
        Assert.Equal(0, await BuyMallCardAsync(relogged, ct));
        Assert.Equal(11200, Scalar<long>(host, $"SELECT a.cera FROM accounts a JOIN characters c USING(account_id) WHERE c.character_id={winner}"));

        var losingClient = firstWon ? second : first;
        var loserName = firstWon ? "SecondName" : "FirstName";
        Assert.Equal([0, 0x18], await SubmitAsync(losingClient, loserName, oldName, ct));
        await losingClient.SendAsync(0x02B5, WireClient.DStrings(oldName), ct);
        Assert.Equal([0, 0x18], (await losingClient.ReadUntilAsync(frame => frame.Is(1, 0x02B5), ct)).Body.ToArray());
        await host.ExecuteSqlAsync("UPDATE character_rename_history SET changed_at=changed_at-181*86400;", ct);
        await losingClient.SendAsync(0x02B5, WireClient.DStrings(oldName), ct);
        Assert.Equal([1], (await losingClient.ReadUntilAsync(frame => frame.Is(1, 0x02B5), ct)).Body.ToArray());
    }

    [PvfFact]
    public async Task A_failed_card_debit_rolls_back_the_name_and_leaves_the_card_available_after_reconnect()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var host = await CharacterizationHost.StartAsync(null, ct);
        await host.ExecuteSqlAsync(
            "INSERT INTO initialization_settings(kind,revision,input,updated_at,updated_by) VALUES('character',1," +
            $"'{{\"Level\":30,\"PersonalCargoLevel\":8,\"Items\":[{{\"ItemId\":{MallCard},\"Count\":1}}]}}',0,'CharacterRenameWireTests');", ct);
        using var player = await ConnectAsync(host, "rename-failure", create: true, ct);
        await player.CreateCharacterAsync("NameBefore", ct);
        var id = Scalar<long>(host, "SELECT character_id FROM characters WHERE name='NameBefore'");
        var cardSlot = Scalar<long>(host, CardSql("slot_index", id, MallCard));
        await host.ExecuteSqlAsync($"""
            CREATE TRIGGER refuse_rename_debit BEFORE DELETE ON item_slots
            WHEN old.owner_scope='character' AND old.owner_id={id} AND old.list_type=0 AND old.slot_index={cardSlot}
            BEGIN SELECT RAISE(ABORT, 'test debit failure'); END;
            """, ct);

        await player.SendAsync(Rename, [0, .. WireClient.DStrings("NameBefore", "NameAfter"), 4], ct);
        await player.ReadUntilClosedAsync(ct);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(1, Rename) && frame.Body[0] == 1);
        Assert.Equal("NameBefore", Scalar<string>(host, $"SELECT name FROM characters WHERE character_id={id}"));
        Assert.Equal(1, Scalar<long>(host, CardSql("count", id, MallCard)));
        Assert.Equal(0, Scalar<long>(host, "SELECT count(*) FROM character_rename_history"));

        await host.ExecuteSqlAsync("DROP TRIGGER refuse_rename_debit;", ct);
        using var relogged = await ConnectAsync(host, "rename-failure", create: false, ct);
        AssertFlags(await ReadRosterAsync(relogged, ct), "NameBefore", 1, 1);
        Assert.Equal([1], await SubmitAsync(relogged, "NameBefore", "NameAfter", ct));
        Assert.Equal(id, Scalar<long>(host, "SELECT character_id FROM characters WHERE name='NameAfter'"));
    }

    private static async Task<WireClient> ConnectAsync(CharacterizationHost host, string login, bool create, CancellationToken ct)
    {
        var (memberId, ticket) = create ? await host.RegisterAndIssueTicketAsync(login, ct) : await host.IssueTicketAsync(login, ct);
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            await tcp.ConnectAsync(IPAddress.Loopback, host.GamePort, ct);
            var player = new WireClient(login, tcp);
            await player.LoginAsync(memberId, ticket, ct);
            return player;
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    private static async Task<WireFrame> ReturnAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(7, [], ct);
        return await ReadReturnedRosterAsync(player, ct);
    }

    private static async Task<WireFrame> ReadReturnedRosterAsync(WireClient player, CancellationToken ct)
    {
        Assert.Equal([1], (await player.ReadUntilAsync(frame => frame.Is(1, 7), ct)).Body.ToArray());
        return await player.ReadUntilAsync(frame => frame.Is(0, 2) && frame.Body[0] == 2, ct);
    }

    private static async Task AssertCardDeltaAsync(WireClient player, long slot, int itemId, int count, CancellationToken ct)
    {
        var frame = await player.ReadUntilAsync(frame => frame.Is(0, 0x000E) && frame.Body.Length >= 13
            && frame.Body[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body.Slice(1, 2)) == 1
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.Body.Slice(3, 2)) == slot, ct);
        Assert.Equal(itemId, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.Slice(5, 4)));
        Assert.Equal(count, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.Slice(9, 4)));
    }

    private static async Task<WireFrame> ReadRosterAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(8, [0xFF, 0xFF, 2], ct);
        return await player.ReadUntilAsync(frame => frame.Is(0, 2) && frame.Body[0] == 2, ct);
    }

    private static async Task<byte> BuyMallCardAsync(WireClient player, CancellationToken ct)
    {
        var body = new byte[19];
        body[2] = 1;
        body[5] = 0xFF;
        body[6] = 0xFF;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), 100902);
        await player.SendAsync(0x0040, body, ct);
        var response = await player.ReadUntilAsync(frame => frame.Is(1, 0x0040), ct);
        return response.Body[0];
    }

    private static void AssertFlags(WireFrame roster, string name, byte first, byte second)
    {
        var encoded = Encoding.UTF8.GetBytes(name);
        Assert.Equal(encoded, roster.Body.Slice(24, encoded.Length).ToArray());
        Assert.Equal([first, second], roster.Body.Slice(24 + encoded.Length, 2).ToArray());
    }

    private static async Task<byte[]> SubmitAsync(WireClient player, string oldName, string newName, CancellationToken ct)
    {
        await player.SendAsync(Rename, [0, .. WireClient.DStrings(oldName, newName), 4], ct);
        return (await player.ReadUntilAsync(frame => frame.Is(1, Rename), ct)).Body.ToArray();
    }

    private static string CardSql(string column, long character, int item = Card) =>
        $"SELECT s.{column} FROM item_slots s JOIN items i ON s.core_uid=i.item_uid WHERE s.owner_scope='character' " +
        $"AND s.owner_id={character} AND s.list_type=0 AND substr(hex(i.item_core),3,8)='{Convert.ToHexString(BitConverter.GetBytes(item))}'";

    private static T Scalar<T>(CharacterizationHost host, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={host.DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Assert.IsType<T>(command.ExecuteScalar());
    }
}
