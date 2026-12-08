using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class AdventurerTrainingWireTests
{
    [PvfFact]
    public async Task Seria_room_house_is_replaced_on_open_and_removed_on_close()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new TrainingClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var activities = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
        const int eventId = 60502;
        Task Change(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await activities.ChangeAsync(change, "training-npc-wire", clock.Now, ct);
                await domainEvents.EnqueueAsync(new ManagedEventConfigurationChanged(eventId,
                    result.Entries.Single(entry => entry.EventId == eventId).Revision), ct);
                return result;
            }));
        await Change(new(eventId, 0, "configure", Title: "Training", ShortName: "Train",
            Description: "", StartNotice: "", EndNotice: "", StartsAt: clock.Now.AddHours(-1), EndsAt: clock.Now.AddHours(1)));
        using var player = await server.EnterWorldAsync("keeper", "training-npc", "Keeper", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1, last_inn_town_id=2;", ct));
        var spawn = player.Frames.Where(IsHouse).ToArray();
        Assert.Equal((byte)2, Assert.Single(spawn).Body[0]);

        await Change(new(eventId, 1, "enable"));
        Assert.Equal((byte)2, (await player.ReadUntilAsync(IsHouse, ct)).Body[0]);
        Assert.Equal((byte)1, (await player.ReadUntilAsync(IsHouse, ct)).Body[0]);
        await Change(new(eventId, 2, "disable"));
        Assert.Equal((byte)2, (await player.ReadUntilAsync(IsHouse, ct)).Body[0]);
    }

    private static bool IsHouse(WireFrame frame) =>
        frame.Is(0, 0x027F) && frame.Body.IndexOf("[npc]3093 "u8) >= 0;

    [PvfFact]
    public async Task Town_chat_raises_an_adventurer_across_relogin_and_settles_one_completion_mail()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new TrainingClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["AdventurerTraining:CompletionGold"] = "321",
                ["AdventurerTraining:CompletionItemId"] = "490002636",
                ["AdventurerTraining:CompletionItemCount"] = "3",
            },
        }, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(17);
        using var player = await server.EnterWorldAsync("trainer", "training", "Trainer", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=17, exp={experience} WHERE character_id=1;", ct));
        using var guest = await server.EnterWorldAsync("guest", "training-guest", "Guest", ct);
        await player.MoveToSharedAreaAsync(ct);
        await guest.MoveToSharedAreaAsync(ct);

        Assert.Contains("未开放", await ChatAsync(player, "!raise", ct));
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var id = (await events.ListAsync(clock.Now, ct)).Entries.Single(entry => entry.Type == "adventurer-training").EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 0, "configure", Title: "Training", ShortName: "Train",
                Description: "Public area chat !raise", StartNotice: "", EndNotice: "",
                StartsAt: clock.Now.AddDays(-1), EndsAt: clock.Now.AddDays(3)), "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(id, 1, "enable"), "fixture", clock.Now, ct);
        }));
        await guest.FenceAsync(ct);
        Assert.DoesNotContain(guest.Frames, IsTrainingLine);
        Assert.Contains("17 级", await ChatAsync(guest, "!raise name Guest", ct));
        Assert.Empty(await server.QueryAsync("SELECT account_id FROM event_adventurer_training;", ct));

        Assert.Contains("!raise name", await ChatAsync(player, "!raise", ct));
        Assert.Contains("名字须", await ChatAsync(player, "!raise name Invalid_1", ct));
        Assert.Contains("已为 小海 命名", await ChatAsync(player, "!raise name 小海", ct));
        Assert.Contains("需要 5 岁", await ChatAsync(player, "!raise work", ct));
        Assert.Contains("当前活动积分 24、活动币 6", await ChatAsync(player, "!raise supply", ct));
        Assert.Contains("已领过", await ChatAsync(player, "!raise supply", ct));
        for (var i = 0; i < 3; i++)
            Assert.Contains("兴趣活动完成", await ChatAsync(player, "!raise hobby", ct));
        Assert.Contains("经验 26/76", await ChatAsync(player, "!raise work", ct));

        var first = await ChatAsync(player, "!raise vacation", ct);
        Assert.Equal(first, await ChatAsync(player, "!raise vacation", ct));
        var initialAction = Move(first, pearl: true);
        var second = await ChatAsync(player, initialAction, ct);
        Assert.Contains("1-2，气量 1，得分 3", second);
        var expectedSequence = player.LastOutboundSequence;
        var beforeReplay = player.Frames.Count();
        await SendChatAsync(player, initialAction, ct, expectedSequence);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeReplay), IsTrainingLine);
        Assert.Equal(second, await ChatAsync(player, initialAction, ct));

        var (mid, ticket) = await server.IssueTicketAsync("training", ct);
        using var next = await server.ConnectAsync("second-character", ct);
        await next.LoginAsync(mid, ticket, ct);
        await next.CreateCharacterAsync("TrainerNext", ct);
        await server.ExecuteSqlAsync($"UPDATE characters SET level=17, exp={experience} WHERE character_id=3;", ct);
        await next.SelectCharacterAsync(ct, rosterIndex: 1);
        Assert.Contains(next.Frames, frame => frame.Is(0, 0x006C) && frame.Body.IndexOf("!raise"u8) >= 0);
        await next.MoveToSharedAreaAsync(ct);
        Assert.Equal(second, await ChatAsync(next, "!raise", ct));
        Assert.Contains("经验 55/76", await FinishDiveAsync(next, second, start: 2, ct));

        Assert.Contains("2-1", await ChatAsync(next, "!raise vacation", ct));
        clock.Now = clock.Now.AddSeconds(121);
        Assert.Contains("已超时", await ChatAsync(next, "!raise swim 2 1 1", ct));
        var lastDive = await ChatAsync(next, "!raise vacation", ct);
        Assert.Contains("3-1", lastDive);
        var ending = await FinishDiveAsync(next, lastDive, start: 1, ct);
        Assert.Contains("20 岁", ending);
        Assert.Contains("成年奖励已寄给当前角色", ending);
        Assert.Contains("已完成 1/5 轮", ending);
        Assert.Contains("没有进行中", await ChatAsync(next, "!raise swim 3 4 1", ct));
        Assert.Contains("本轮已完成", await ChatAsync(next, "!raise hobby", ct));

        var mail = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(DISTINCT m.message_id), SUM(a.gold_amount), MAX(m.receiver_character_id),
                MAX(CASE WHEN a.asset_kind='gold' THEN a.attachment_id END),
                MAX(CASE WHEN a.item_template_id=490002636 AND a.item_count=3 THEN a.attachment_id END)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'adventurer-training:%';
            """, ct));
        Assert.Equal(new object[] { 1L, 321L, 3L }, mail.Take(3));
        var attachment = checked(0x40000000u + Convert.ToUInt32(mail[3]));
        var beforeClaim = Assert.Single(await server.QueryAsync("SELECT carried_gold FROM character_stats WHERE character_id=3;", ct));
        await next.SendAsync(0x005F, BitConverter.GetBytes(attachment), ct);
        var claim = await next.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        Assert.Equal(1, claim.Body[0]);
        await next.SendAsync(0x005F, BitConverter.GetBytes(attachment), ct);
        var duplicate = await next.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        Assert.Equal(0, duplicate.Body[0]);
        var afterClaim = Assert.Single(await server.QueryAsync("SELECT carried_gold FROM character_stats WHERE character_id=3;", ct));
        Assert.Equal(321, Convert.ToInt64(afterClaim[0]) - Convert.ToInt64(beforeClaim[0]));
        Assert.NotNull(mail[4]);
        var itemAttachment = checked(0x40000000u + Convert.ToUInt32(mail[4]));
        await next.SendAsync(0x005F, BitConverter.GetBytes(itemAttachment), ct);
        var itemClaim = await next.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        Assert.Equal(1, itemClaim.Body[0]);
        await next.SendAsync(0x005F, BitConverter.GetBytes(itemAttachment), ct);
        Assert.Equal(0, (await next.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        var itemState = Assert.Single(await server.QueryAsync(
            "SELECT claimed_flag, item_count FROM mailbox_attachments WHERE attachment_id=" + mail[4], ct));
        Assert.Equal(new object[] { 1L, 3L }, itemState);
        var bag = Assert.Single(await server.QueryAsync("""
            SELECT COALESCE(SUM(count),0) FROM item_slots
            WHERE owner_scope='character' AND owner_id=3 AND kind='template' AND id=490002636;
            """, ct));
        Assert.Equal(3L, bag[0]);
        Assert.Contains("已开启下一轮", await ChatAsync(next, "!raise restart", ct));
        Assert.Contains("已为 次轮 命名", await ChatAsync(next, "!raise name 次轮", ct));
        Assert.Contains("已领过", await ChatAsync(next, "!raise supply", ct));
        clock.Now = clock.Now.AddDays(1);
        Assert.Contains("补给已领取", await ChatAsync(next, "!raise supply", ct));
        Assert.Contains("4-1", await ChatAsync(next, "!raise vacation", ct));
        Assert.Contains("本局没有结算奖励", await ChatAsync(next, "!raise cancel 4", ct));
        Assert.Contains("没有进行中", await ChatAsync(next, "!raise cancel 4", ct));
        Assert.Contains("次轮 1 岁", await ChatAsync(next, "!raise", ct));
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 2, "disable"), "fixture", clock.Now, ct);
        }));
        Assert.Contains("未开放", await ChatAsync(next, "!raise vacation", ct));
    }

    private static async Task<string> FinishDiveAsync(WireClient player, string prompt, int start, CancellationToken ct)
    {
        for (var step = start; step <= 4; step++)
            prompt = await ChatAsync(player, Move(prompt, pearl: step != 3), ct);
        Assert.Contains("海底采集结束，得分 10", prompt);
        return prompt;
    }

    private static string Move(string prompt, bool pearl)
    {
        var match = Regex.Match(prompt, @"海底采集 (\d+)-(\d+).*鱼群在 ([1-3])，珍珠在 ([1-3])");
        Assert.True(match.Success, prompt);
        return $"!raise swim {match.Groups[1].Value} {match.Groups[2].Value} {match.Groups[pearl ? 4 : 3].Value}";
    }

    private static async Task<string> ChatAsync(WireClient client, string text, CancellationToken ct)
    {
        await SendChatAsync(client, text, ct);
        var reply = await client.ReadUntilAsync(IsTrainingLine, ct);
        return Encoding.UTF8.GetString(reply.Body[5..]);
    }

    private static Task SendChatAsync(WireClient client, string text, CancellationToken ct, ushort? replay = null)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        var body = new byte[11 + utf8.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), utf8.Length);
        utf8.CopyTo(body, 11);
        return client.SendAsync(0x0011, body, ct, replaySequence: replay);
    }

    private static bool IsTrainingLine(WireFrame frame) =>
        frame.Is(0, 0x01F7) && frame.Body.Length >= 5 && frame.Body[5..].StartsWith("[养成] "u8);

    private sealed class TrainingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
