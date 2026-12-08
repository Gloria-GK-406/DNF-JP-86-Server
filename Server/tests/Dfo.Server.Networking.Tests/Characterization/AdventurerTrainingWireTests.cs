using System.Buffers.Binary;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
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
    public async Task Native_house_activity_town_and_vacation_settle_only_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new TrainingClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["AdventurerTraining:CoinDropPercent"] = "100",
                ["AdventurerTraining:CompletionGold"] = "321",
                ["AdventurerTraining:CompletionItemId"] = "490002636",
                ["AdventurerTraining:CompletionItemCount"] = "3",
            },
        }, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(55);
        using var player = await server.EnterWorldAsync("trainer", "training", "Trainer", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET tutorial_completed=1, last_inn_town_id=2, level=55, exp={experience};", ct));

        await MoveAsync(player, 29, 0, ct);
        Assert.DoesNotContain(player.Frames, IsState);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        const int id = IAdventurerTrainingDomainService.EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 0, "configure", Title: "Training", ShortName: "Train",
                Description: "", StartNotice: "", EndNotice: "",
                StartsAt: clock.Now.AddDays(-1), EndsAt: clock.Now.AddDays(3)), "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(id, 1, "enable"), "fixture", clock.Now, ct);
        }));

        var training = server.Services.GetRequiredService<IAdventurerTrainingDomainService>();
        Assert.True(server.Services.GetRequiredService<ISelectedSessionDomainService>()
            .TryGetInWorld(new CharacterId(player.WireUserId), out var session));
        var selected = session!;
        Task Mutate(Func<ValueTask> action) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, action));
        await Mutate(async () =>
        {
            var run = Guid.NewGuid();
            for (var i = 0; i < 5; i++)
                await training.RecordClearAsync(selected.AccountId, Guid.NewGuid(), 4, 55, clock.Now, ct);
            await training.RecordClearAsync(selected.AccountId, run, 4, 55, clock.Now, ct);
            await training.RecordClearAsync(selected.AccountId, run, 4, 55, clock.Now, ct);
            await training.RecordClearAsync(selected.AccountId, Guid.NewGuid(), 4, 86, clock.Now, ct);
            var inventory = server.Services.GetRequiredService<IItemDeliveryDomainService>();
            var generator = server.Services.GetRequiredService<IMonsterDropDomainService>();
            var context = new MonsterDropContext(new(run), 4, 35, new(0, 0), 101, DungeonDifficulty.Normal,
                1, 55, 0, selected.CharacterId, [new(selected.AccountId, selected.CharacterId)], DropDrawMultipliers.Default)
            { AllowsActivityMonsterDrops = true };
            var drops = await generator.GenerateGroundAsync(1, context, ct);
            Assert.Single(drops, drop => drop.ItemId == 490002636 && drop.Count == 1);
            Assert.DoesNotContain(await generator.GenerateGroundAsync(1, context with { AllowsActivityMonsterDrops = false }, ct),
                drop => drop.ItemId == 490002636);
            await inventory.GrantToInventoryAsync(selected.AccountId, selected.CharacterId, [new(490002636, 6)], "test", ct, mailOverflow: false);
        });
        for (var i = 0; i <= 40; i++)
        {
            clock.Now = CharacterizationHost.Now.AddSeconds(i * 30);
            await Mutate(async () => { await training.RecordOnlineAsync(selected, clock.Now, ct); });
        }

        var before = player.Frames.Count();
        await MoveAsync(player, 29, 1, ct);
        Assert.DoesNotContain(player.Frames.Skip(before), IsState);
        await MoveAsync(player, 29, 0, ct);
        Assert.Equal((Age: 0, Experience: 0, Mood: 10, Points: 13, Coins: 6), ReadState(player.Frames.Last(IsState)));

        Assert.Equal(1, (await ActionAsync(player, 0x0352, WireClient.DStrings("Sea"), ct)).Body[0]);
        Assert.Equal(0, (await ActionAsync(player, 0x0352, WireClient.DStrings("Again"), ct)).Body[0]);
        await MoveAsync(player, 29, 1, ct);
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        Assert.Equal((1, 3, 10, 12, 5), ReadState(player.Frames.Last(IsState)));

        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Experience',90,'$.Mood',0);
            """, ct);
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Mood',1);
            """, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        Assert.Equal((5, 100, 0, 9, 6), ReadState(player.Frames.Last(IsState)));

        await player.SendAsync(0x0010, [.. CharacterizationSteps.U32(6005), 0, 0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0], ct);
        await player.FenceAsync(ct);
        var run = server.Services.GetRequiredService<IDungeonRunQueryDomainService>().Find(selected.CharacterId);
        Assert.Equal(DungeonRunKind.AdventurerVacation, run?.Layout.Mode.Kind);
        await player.SendAsync(0x0025, new byte[8], ct);
        await player.FenceAsync(ct);
        await ReportAsync(player, 10, 0, 1, ct);
        await ReportAsync(player, 10, 0, 1, ct);
        await ReportAsync(player, 60, 0, 2, ct);
        Assert.Equal((100L, 4L, 4L), await StoredAsync(server, ct));

        clock.Now = clock.Now.AddSeconds(11);
        await ReportAsync(player, 60, 11000, 2, ct);
        Assert.Equal((5, 135, 6, 4, 5), ReadState(player.Frames.Last(IsState)));
        await ReportAsync(player, 60, 11000, 2, ct);
        Assert.Equal((135L, 4L, 5L), await StoredAsync(server, ct));

        await player.SendAsync(0x002A, [], ct);
        await player.FenceAsync(ct);
        await MoveAsync(player, 29, 0, ct);
        await MoveAsync(player, 29, 1, ct);
        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Experience',2410);
            """, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        Assert.Equal((20, 2412, 9, 3, 4), ReadState(player.Frames.Last(IsState)));
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        var mail = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(DISTINCT m.message_id), SUM(a.gold_amount),
                MAX(CASE WHEN a.item_template_id=490002636 AND a.item_count=3 THEN a.attachment_id END)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'adventurer-training:%';
            """, ct));
        Assert.Equal(new object[] { 1L, 321L }, mail.Take(2));
        var attachment = checked(0x40000000u + Convert.ToUInt32(mail[2]));
        Assert.Equal(1, (await ActionAsync(player, 0x005F, BitConverter.GetBytes(attachment), ct)).Body[0]);
        Assert.Equal(0, (await ActionAsync(player, 0x005F, BitConverter.GetBytes(attachment), ct)).Body[0]);
        Assert.Equal((2412L, 3L, 7L), await StoredAsync(server, ct));
        Assert.Equal(1, (await ActionAsync(player, 0x0354, [], ct)).Body[0]);
        Assert.Equal((0, 0, 10, 3, 7), ReadState(player.Frames.Last(IsState)));
        byte[] purchase = [.. CharacterizationSteps.U32(10157957), .. CharacterizationSteps.U32(1),
            .. CharacterizationSteps.U32(175), .. CharacterizationSteps.U32(3094)];
        Assert.Equal(0, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        await Mutate(async () =>
        {
            var inventory = server.Services.GetRequiredService<IItemDeliveryDomainService>();
            await inventory.GrantToInventoryAsync(selected.AccountId, selected.CharacterId,
                [new(490002636, 8)], "test", ct, mailOverflow: false);
        });
        Assert.Equal(1, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        Assert.Equal((0L, 3L, 0L), await StoredAsync(server, ct));
        Assert.Equal(0, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        await MoveAsync(player, 2, 0, ct);
        Assert.Equal(0, (await ActionAsync(player, 0x0352, WireClient.DStrings("Outside"), ct)).Body[0]);
    }

    private static bool IsState(WireFrame frame) => frame.Is(0, 0x0315);

    private static (int Age, int Experience, int Mood, int Points, int Coins) ReadState(WireFrame frame)
    {
        var body = frame.Body;
        var nameLength = BinaryPrimitives.ReadInt32LittleEndian(body[1..]);
        var status = body[(5 + nameLength)..];
        return (status[0], BinaryPrimitives.ReadInt32LittleEndian(status[1..]), status[5],
            BinaryPrimitives.ReadInt32LittleEndian(status[6..]), BinaryPrimitives.ReadInt32LittleEndian(status[14..]));
    }

    private static async Task MoveAsync(WireClient player, byte town, byte area, CancellationToken ct)
    {
        var body = Convert.FromHexString("01013E07FF00050100000000000000");
        body[0] = town;
        body[1] = area;
        await player.SendAsync(0x0024, body, ct);
        await player.FenceAsync(ct);
    }

    private static async Task<WireFrame> ActionAsync(WireClient player, ushort type, byte[] body, CancellationToken ct)
    {
        await player.SendAsync(type, body, ct);
        var reply = await player.ReadUntilAsync(frame => frame.Is(1, type), ct);
        await player.FenceAsync(ct);
        return reply;
    }

    private static async Task ReportAsync(WireClient player, int score, int elapsed, byte phase, CancellationToken ct)
    {
        await player.SendAsync(0x0355, [.. BitConverter.GetBytes(score), .. BitConverter.GetBytes(elapsed), 0, 0, 0, 0, phase], ct);
        await player.FenceAsync(ct);
    }

    private static async Task<(long Experience, long Points, long Coins)> StoredAsync(CharacterizationHost server, CancellationToken ct)
    {
        var row = Assert.Single(await server.QueryAsync("""
            SELECT json_extract(progress,'$.Experience'),json_extract(progress,'$.Points'),
                (SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND kind='template' AND id=490002636)
            FROM event_adventurer_training;
            """, ct));
        return (Convert.ToInt64(row[0]), Convert.ToInt64(row[1]), Convert.ToInt64(row[2]));
    }

    private sealed class TrainingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
