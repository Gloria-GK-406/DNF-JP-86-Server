using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class HotDealWireTests
{
    [PvfFact]
    public async Task Underfoot_plaza_replaces_or_removes_the_specialist_after_campaign_changes()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = CharacterizationHost.Now;
        var settings = new Dictionary<string, string?>
        {
            ["HotDeal:Enabled"] = "true",
            ["HotDeal:Offers:0:StartsAt"] = now.AddHours(-1).ToString("O", CultureInfo.InvariantCulture),
            ["HotDeal:Offers:0:EndsAt"] = now.AddHours(1).ToString("O", CultureInfo.InvariantCulture),
            ["HotDeal:Offers:0:Name"] = "Demo",
            ["HotDeal:Offers:0:ItemId"] = "490003227",
            ["HotDeal:Offers:0:Stock"] = "2",
            ["HotDeal:Offers:0:Quantity"] = "1",
            ["HotDeal:Offers:0:Gold"] = "2000",
            ["HotDeal:Offers:0:Hearts"] = "35",
        };
        await using var server = await CharacterizationHost.StartAsync(new() { Settings = settings }, ct);
        var exp = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(50);
        using var player = await server.EnterWorldAsync("plaza", "hot-deal-npc", "HotDealNpc", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=50, exp={exp}, tutorial_completed=1, last_inn_town_id=2", ct));
        Assert.DoesNotContain(player.Frames, IsSpecialist);
        var move = Convert.FromHexString("02024C04BE00050100000000000000");
        await player.SendAsync(0x0024, move, ct);
        await player.ReadUntilAsync(IsSpecialist, ct);
        Assert.Equal([2], Operations(player.Frames));

        var before = player.Frames.Count();
        await SetCampaignAsync(server, now.AddDays(-1), now.AddDays(1), ct);
        await player.ReadUntilAsync(frame => IsSpecialist(frame) && frame.Body[0] == 1, ct);
        Assert.Equal([2, 1], Operations(player.Frames.Skip(before)).TakeLast(2));

        before = player.Frames.Count();
        await ChangeCampaignAsync(server, new(10540, 2, "disable"), now, ct);
        await player.ReadUntilAsync(IsSpecialist, ct);
        await player.FenceAsync(ct);
        Assert.Equal([2], Operations(player.Frames.Skip(before)));
    }

    [PvfFact]
    public async Task Quotes_payments_stock_account_limit_and_mail_claim_use_the_live_game_routes()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var start = DateTimeOffset.Parse("2026-12-05T06:00:00+08:00", CultureInfo.InvariantCulture);
        var clock = new SaleClock(start.AddSeconds(-1));
        var settings = new Dictionary<string, string?> { ["HotDeal:Enabled"] = "true" };
        Offer(0, start, 490003227, 2);
        Offer(1, start.AddHours(1), 490003228, 1);
        Offer(2, start.AddDays(1), 2147483647, 1);
        Offer(3, start.AddDays(1).AddHours(1), 490003228, 1);
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock, Settings = settings }, ct);
        await SetCampaignAsync(server, start.AddDays(-1), start.AddDays(3), ct);

        using var first = await EnterAsync("HotFirst", 45, 1000);
        using var second = await EnterAsync("HotSecond", 0, 5_000);
        using var third = await EnterAsync("HotThird", 0, 5_000);
        await SendAsync(first, "!hotdeal");
        await NoticeAsync(first, "没有开放");
        clock.MoveTo(start);
        var code = await QuoteAsync(first, "库存 2");
        await SendAsync(second, $"!hotdeal buy {code}");
        await NoticeAsync(second, "余额不足");
        await SendAsync(first, $"!hotdeal gold {code}");
        await NoticeAsync(first, "余额不足");
        Assert.Equal(0, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(code, await QuoteAsync(first, "库存 2"));

        await SendAsync(first, $"!hotdeal buy {code}");
        await NoticeAsync(first, "购买成功");
        Assert.Contains(first.Frames, frame => frame.Is(0, 0x000E));
        Assert.Equal(10, await ScalarAsync("SELECT sum(count) FROM item_slots WHERE id=490003226"));
        var attachment = await ScalarAsync("SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=490003227");
        await first.SendAsync(0x005F, BitConverter.GetBytes(checked(0x40000000u + (uint)attachment)), ct);
        var claim = await first.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        Assert.Equal(1, claim.Body[0]);
        Assert.Equal(1, await ScalarAsync("SELECT sum(count) FROM item_slots WHERE id=490003227"));
        await SendAsync(first, $"!hotdeal buy {code}");
        await NoticeAsync(first, "账号今日已购");
        Assert.Equal(10, await ScalarAsync("SELECT sum(count) FROM item_slots WHERE id=490003226"));
        await second.FenceAsync(ct);
        Assert.DoesNotContain(second.Frames, frame => frame.Is(0, 0x000C)
            && Encoding.ASCII.GetString(frame.Body).Contains("!hotdeal", StringComparison.Ordinal));
        Assert.DoesNotContain(second.Frames, frame => frame.Is(0, 0x01F7)
            && NoticeText(frame).Contains("购买成功", StringComparison.Ordinal));

        await Task.WhenAll(SendAsync(second, $"!hotdeal gold {code}"), SendAsync(third, $"!hotdeal gold {code}"));
        var outcomes = await Task.WhenAll(NoticeAsync(second, "购买成功", "售罄"), NoticeAsync(third, "购买成功", "售罄"));
        Assert.Single(outcomes, text => text.Contains("购买成功", StringComparison.Ordinal));
        Assert.Single(outcomes, text => text.Contains("售罄", StringComparison.Ordinal));
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=490003227"));
        Assert.Equal(8000, await ScalarAsync("SELECT sum(carried_gold) FROM character_stats WHERE character_id IN (SELECT character_id FROM characters WHERE name IN ('HotSecond','HotThird'))"));

        var (account, ticket) = await server.IssueTicketAsync("account-HotFirst", ct);
        using var alternate = await server.ConnectAsync("alternate", ct);
        await alternate.LoginAsync(account, ticket, ct);
        await alternate.CreateCharacterAsync("HotOther", ct);
        await alternate.SelectCharacterAsync(ct, 1);
        await alternate.MoveToSharedAreaAsync(ct);
        await SendAsync(alternate, $"!hotdeal buy {code}");
        await NoticeAsync(alternate, "账号今日已购");

        clock.MoveTo(start.AddHours(1));
        var unsoldAccount = outcomes[0].Contains("售罄", StringComparison.Ordinal) ? second : third;
        var nextCode = await QuoteAsync(unsoldAccount, "库存 1");
        await SendAsync(third, $"!hotdeal gold {code}");
        await NoticeAsync(third, "报价已变化");
        Assert.NotEqual(code, nextCode);
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));

        clock.MoveTo(start.AddDays(1));
        var invalidCode = await QuoteAsync(second, "库存 1");
        await SendAsync(second, $"!hotdeal gold {invalidCode}");
        await NoticeAsync(second, "购买未完成");
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(8000, await ScalarAsync("SELECT sum(carried_gold) FROM character_stats WHERE character_id IN (SELECT character_id FROM characters WHERE name IN ('HotSecond','HotThird'))"));
        Assert.Equal(0, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=2147483647"));

        clock.MoveTo(start.AddDays(1).AddHours(1));
        var dayTwoCode = await QuoteAsync(second, "库存 1");
        await SendAsync(second, $"!hotdeal gold {dayTwoCode}");
        await NoticeAsync(second, "购买成功");
        Assert.Equal(3, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(1, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=490003228"));

        void Offer(int index, DateTimeOffset from, int item, int stock)
        {
            var prefix = $"HotDeal:Offers:{index}:";
            settings[prefix + "StartsAt"] = from.ToString("O", CultureInfo.InvariantCulture);
            settings[prefix + "EndsAt"] = from.AddHours(1).ToString("O", CultureInfo.InvariantCulture);
            settings[prefix + "Name"] = $"演练货单{index}";
            settings[prefix + "ItemId"] = item.ToString(CultureInfo.InvariantCulture);
            settings[prefix + "Stock"] = stock.ToString(CultureInfo.InvariantCulture);
            settings[prefix + "Quantity"] = "1";
            settings[prefix + "Gold"] = "2000";
            settings[prefix + "Hearts"] = "35";
        }

        async Task<WireClient> EnterAsync(string name, int hearts, int gold)
        {
            var player = await server.EnterWorldAsync(name, $"account-{name}", name, ct, async () =>
            {
                await server.ExecuteSqlAsync($"""
                    UPDATE character_stats SET carried_gold={gold}
                    WHERE character_id=(SELECT character_id FROM characters WHERE name='{name}');
                    """, ct);
                if (hearts > 0)
                {
                    var core = new byte[82];
                    core[0] = 2;
                    BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), 490003226);
                    BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), hearts);
                    await server.ExecuteSqlAsync($"""
                        INSERT INTO items(item_core) VALUES(X'{Convert.ToHexString(core)}');
                        INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                        SELECT 'character',character_id,0,121,'template',490003226,last_insert_rowid(),{hearts}
                        FROM characters WHERE name='{name}';
                        """, ct);
                }
            });
            await player.MoveToSharedAreaAsync(ct);
            return player;
        }

        Task SendAsync(WireClient player, string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            var body = new byte[11 + bytes.Length];
            body[0] = 3;
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), bytes.Length);
            bytes.CopyTo(body, 11);
            return player.SendAsync(0x0011, body, ct);
        }

        async Task<string> QuoteAsync(WireClient player, string inventory)
        {
            await SendAsync(player, "!hotdeal");
            await NoticeAsync(player, inventory);
            var instructions = await NoticeAsync(player, "!hotdeal buy ");
            return instructions.Split(' ')[^1];
        }

        async Task<string> NoticeAsync(WireClient player, params string[] wanted)
        {
            var frame = await player.ReadUntilAsync(frame => frame.Is(0, 0x01F7) && frame.Body.Length >= 5
                && frame.Body[0] == 2 && wanted.Any(value => NoticeText(frame).Contains(value, StringComparison.Ordinal)), ct);
            return NoticeText(frame);
        }

        async Task<long> ScalarAsync(string sql) => Convert.ToInt64(Assert.Single(await server.QueryAsync(sql, ct))[0]);
    }

    [PvfFact]
    public async Task Native_panel_queries_validates_slot_and_buys_once_through_the_mail_transaction()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var start = DateTimeOffset.Parse("2026-12-05T06:00:00+08:00", CultureInfo.InvariantCulture);
        var clock = new SaleClock(start);
        var settings = new Dictionary<string, string?> { ["HotDeal:Enabled"] = "true", ["HotDeal:NativePanelEnabled"] = "true" };
        for (var index = 0; index < 2; index++)
        {
            var prefix = $"HotDeal:Offers:{index}:";
            settings[prefix + "StartsAt"] = start.AddHours(index).ToString("O", CultureInfo.InvariantCulture);
            settings[prefix + "EndsAt"] = start.AddHours(index + 1).ToString("O", CultureInfo.InvariantCulture);
            settings[prefix + "Name"] = $"Test {index}";
            settings[prefix + "ItemId"] = (490003227 + index).ToString(CultureInfo.InvariantCulture);
            settings[prefix + "Stock"] = "2";
            settings[prefix + "Quantity"] = index == 0 ? "1" : "3";
            settings[prefix + "Gold"] = "2000";
            settings[prefix + "Hearts"] = "35";
        }
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock, Settings = settings }, ct);
        await SetCampaignAsync(server, start.AddHours(-1), start.AddDays(1), ct);
        var exp = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(50);
        var core = new byte[82];
        core[0] = 2;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), 490003226);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), 80);
        using var player = await EnterAsync("HotDealNative");
        Assert.Contains(player.Frames, frame => frame.Is(0, 0x006C) && HasNativeCalendarLink(frame.Body));
        await player.FenceAsync(ct);
        var banner = Assert.Single(player.Frames, frame => frame.Is(0, 0x0474));
        Assert.Equal(8, banner.Body.Length);
        Assert.Equal(490003227, BinaryPrimitives.ReadInt32LittleEndian(banner.Body));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(banner.Body[4..]));
        // The calendar is usable before entering the plaza, but an unquoted click cannot buy.
        Assert.Equal(0, State(await SendAsync(2, 121)));
        Assert.Equal(0, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        await MoveToPlazaAsync(player);
        await player.FenceAsync(ct);
        Assert.Single(player.Frames, frame => frame.Is(0, 0x0474));

        var quote = await SendAsync(1, 0);
        Assert.Equal(0, State(quote));
        Assert.Equal(490003227, BinaryPrimitives.ReadInt32LittleEndian(quote.Body[5..]));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(quote.Body[9..]));
        Assert.Equal(2, State(await SendAsync(2, 122)));
        Assert.Equal(0, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));

        clock.MoveTo(start.AddHours(1));
        var refreshed = await SendAsync(2, 121);
        Assert.Equal(0, State(refreshed));
        Assert.Equal(490003228, BinaryPrimitives.ReadInt32LittleEndian(refreshed.Body[5..]));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(refreshed.Body[9..]));
        Assert.Equal(0, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        var purchased = await SendAsync(2, 121);
        Assert.Equal(3, State(purchased));
        Assert.Equal(490003228, BinaryPrimitives.ReadInt32LittleEndian(purchased.Body[5..]));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(purchased.Body[9..]));
        Assert.Equal(45, await ScalarAsync("SELECT sum(count) FROM item_slots WHERE id=490003226"));
        Assert.Equal(1, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=490003228"));
        Assert.Equal(3, await ScalarAsync("SELECT item_count FROM mailbox_attachments WHERE item_template_id=490003228"));
        Assert.Equal(3, State(await SendAsync(1, 0)));
        await ReadNoticeAsync(player, "本账号今日已购");
        Assert.Equal(3, State(await SendAsync(2, 121)));
        Assert.Equal(1, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));

        var attachment = await ScalarAsync("SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=490003228");
        await player.SendAsync(0x005F, BitConverter.GetBytes(checked(0x40000000u + (uint)attachment)), ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        Assert.Equal(3, await ScalarAsync("SELECT sum(count) FROM item_slots WHERE id=490003228"));

        using var second = await EnterAsync("HotDealSecond");
        Assert.Equal(0, State(await SendAsync(1, 0, second)));
        Assert.Equal(1, State(await SendAsync(2, 121, second)));
        Assert.Equal(1, State(await SendAsync(1, 0)));
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));

        await ChangeCampaignAsync(server, new(10540, 2, "enable"), clock.GetUtcNow(), ct);
        Assert.Equal(1, State(await SendAsync(1, 0)));
        Assert.Equal(1, await ScalarAsync("SELECT count(DISTINCT activation_id) FROM hot_deal_purchases"));
        await ChangeCampaignAsync(server, new(10540, 3, "disable"), clock.GetUtcNow(), ct);
        var closed = await SendAsync(1, 0, second);
        Assert.Equal(new byte[] { 0, 0 }, closed.Body);
        await ReadNoticeAsync(second, "没有开放货单");
        using var inactive = await EnterAsync("HotDealClosed");
        await inactive.FenceAsync(ct);
        Assert.DoesNotContain(inactive.Frames, frame => frame.Is(0, 0x0474));

        await ChangeCampaignAsync(server, new(10540, 4, "enable"), clock.GetUtcNow(), ct);
        Assert.Equal(0, State(await SendAsync(2, 121)));
        await ReadNoticeAsync(player, "特卖货单已刷新");
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(2, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=490003228"));
        Assert.Equal(3, State(await SendAsync(2, 121)));
        Assert.Equal(2, await ScalarAsync("SELECT count(DISTINCT activation_id) FROM hot_deal_purchases"));
        Assert.Equal(3, await ScalarAsync("SELECT count(*) FROM hot_deal_purchases"));
        Assert.Equal(3, await ScalarAsync("SELECT count(*) FROM mailbox_attachments WHERE item_template_id=490003228"));
        Assert.Equal(0, State(await SendAsync(1, 0, second)));

        Task<WireClient> EnterAsync(string name) => server.EnterWorldAsync(name, $"account-{name}", name, ct,
            () => server.ExecuteSqlAsync($"""
                UPDATE characters SET level=50, exp={exp}, tutorial_completed=1, last_inn_town_id=2 WHERE name='{name}';
                INSERT INTO items(item_core) VALUES(X'{Convert.ToHexString(core)}');
                INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                SELECT 'character',character_id,0,121,'template',490003226,last_insert_rowid(),80 FROM characters WHERE name='{name}';
                """, ct));

        Task MoveToPlazaAsync(WireClient actor) => actor.SendAsync(0x0024, Convert.FromHexString("02024C04BE00050100000000000000"), ct);

        Task<WireFrame> ReadNoticeAsync(WireClient actor, string phrase) => actor.ReadUntilAsync(
            frame => frame.Is(0, 0x01F7) && frame.Body.Length >= 5 && NoticeText(frame).Contains(phrase, StringComparison.Ordinal), ct);

        async Task<WireFrame> SendAsync(int operation, int slot, WireClient? actor = null)
        {
            var body = new byte[22];
            body.AsSpan(0, 14).Fill(0xAB);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), operation);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), slot);
            actor ??= player;
            await actor.SendAsync(0x049A, body, ct);
            return await actor.ReadUntilAsync(frame => frame.Is(1, 0x049A), ct);
        }

        static int State(WireFrame frame)
        {
            Assert.Equal(21, frame.Body.Length);
            Assert.Equal(1, frame.Body[0]);
            return BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]);
        }

        async Task<long> ScalarAsync(string sql) => Convert.ToInt64(Assert.Single(await server.QueryAsync(sql, ct))[0]);
    }

    private static string NoticeText(WireFrame frame) => Encoding.UTF8.GetString(frame.Body[5..]);

    private static bool HasNativeCalendarLink(ReadOnlySpan<byte> body)
    {
        using var reader = new BinaryReader(new MemoryStream(body.ToArray()));
        var count = reader.ReadUInt16();
        for (var index = 0; index < count; index++)
        {
            var id = reader.ReadUInt16();
            _ = reader.ReadUInt32();
            _ = ReadText();
            _ = ReadText();
            if (!reader.ReadBoolean()) continue;
            _ = reader.ReadUInt16();
            _ = ReadText();
            _ = ReadText();
            _ = ReadText();
            _ = reader.ReadUInt64();
            var link = ReadText();
            _ = ReadText();
            _ = reader.ReadBoolean();
            if (id == 2290) return link == "hot deal event window/0/0";
        }
        return false;

        string ReadText() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    }

    private static bool IsSpecialist(WireFrame frame) => frame.Is(0, 0x027F)
        && frame.Body.Length > 5 && frame.Body[5..].SequenceEqual("[map]2 2[/map][npc]20110 `left` 1100 190 0[/npc]"u8);

    private static IEnumerable<int> Operations(IEnumerable<WireFrame> frames) =>
        frames.Where(IsSpecialist).Select(frame => (int)frame.Body[0]);

    internal static async Task SetCampaignAsync(CharacterizationHost server, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        await ChangeCampaignAsync(server, new(10540, 0, "configure", Title: "Hot Deal", ShortName: "Hot Deal",
            Description: "", StartNotice: "", EndNotice: "", StartsAt: from, EndsAt: to), from.AddHours(1), ct);
        await ChangeCampaignAsync(server, new(10540, 1, "enable"), from.AddHours(1), ct);
    }

    internal static Task ChangeCampaignAsync(CharacterizationHost server, EventChange change, DateTimeOffset at, CancellationToken ct) =>
        TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
            var result = await manager.ChangeAsync(change, "hot-deal-wire-test", at, ct);
            var revision = result.Entries.Single(entry => entry.EventId == 10540).Revision;
            await server.Services.GetRequiredService<IEventService>().EnqueueAsync(new ManagedEventConfigurationChanged(10540, revision), ct);
            return result;
        }));

    private sealed class SaleClock(DateTimeOffset start) : TimeProvider
    {
        private long ticks = start.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void MoveTo(DateTimeOffset at) => Interlocked.Exchange(ref ticks, at.UtcTicks);
    }
}
