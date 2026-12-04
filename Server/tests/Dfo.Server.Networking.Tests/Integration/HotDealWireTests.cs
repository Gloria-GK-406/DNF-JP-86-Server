using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class HotDealWireTests
{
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

    private static string NoticeText(WireFrame frame) => Encoding.UTF8.GetString(frame.Body[5..]);

    private sealed class SaleClock(DateTimeOffset start) : TimeProvider
    {
        private long ticks = start.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void MoveTo(DateTimeOffset at) => Interlocked.Exchange(ref ticks, at.UtcTicks);
    }
}
