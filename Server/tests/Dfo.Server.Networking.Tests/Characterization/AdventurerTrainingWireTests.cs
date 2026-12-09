using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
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
    public async Task Login_grants_one_coin_per_game_day_and_naming_applies_pending_points()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new TrainingClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        const int id = IAdventurerTrainingDomainService.EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 0, "configure", Title: "Training", ShortName: "Train",
                Description: "", StartNotice: "", EndNotice: "",
                StartsAt: clock.Now.AddDays(-1), EndsAt: clock.Now.AddDays(3)), "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(id, 1, "enable"), "fixture", clock.Now, ct);
        }));

        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(17);
        using (var player = await server.EnterWorldAsync("trainer", "training", "Trainer", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET tutorial_completed=1, last_inn_town_id=2, level=17, exp={experience};", ct)))
        {
            Assert.Equal(1L, await MailedAsync(server, 490002636, "daily", ct));
            var firstArrival = player.Frames.Count();
            await MoveAsync(player, 29, 0, ct);
            var firstFrames = player.Frames.Skip(firstArrival).Where(frame => frame.Is(0, 0x0017) || IsState(frame)).ToArray();
            Assert.Collection(firstFrames, frame => Assert.True(frame.Is(0, 0x0017)),
                frame => Assert.Equal((0, 0, 10, 0, 0), ReadState(frame)));
            Assert.Equal(1, (await ActionAsync(player, 0x0352, WireClient.DStrings("Sea"), ct)).Body[0]);
            Assert.Equal((1, 0, 10, 3, 0), ReadState(player.Frames.Last(IsState)));
        }

        var (mid, ticket) = await server.IssueTicketAsync("training", ct);
        using (var sameDay = await server.ConnectAsync("same-day", ct))
        {
            await sameDay.LoginAsync(mid, ticket, ct);
            await sameDay.SelectCharacterAsync(ct);
            Assert.Equal(1L, await MailedAsync(server, 490002636, "daily", ct));
        }

        clock.Now = clock.Now.AddDays(1);
        var (nextMid, nextTicket) = await server.IssueTicketAsync("training", ct);
        using var nextDay = await server.ConnectAsync("next-day", ct);
        await nextDay.LoginAsync(nextMid, nextTicket, ct);
        await nextDay.SelectCharacterAsync(ct);
        Assert.Equal(2L, await MailedAsync(server, 490002636, "daily", ct));
        var reentry = nextDay.Frames.Count();
        await MoveAsync(nextDay, 29, 0, ct);
        var resumeFrames = nextDay.Frames.Skip(reentry).Where(frame => frame.Is(0, 0x0017) || IsState(frame)).ToArray();
        Assert.Collection(resumeFrames, frame =>
        {
            Assert.True(IsState(frame));
            Assert.Equal((1, 0, 10, 6, 0), ReadState(frame));
            Assert.True(frame.Body[5..8].SequenceEqual("Sea"u8));
        }, frame => Assert.True(frame.Is(0, 0x0017)),
            frame => Assert.Equal((1, 0, 10, 6, 0), ReadState(frame)));
    }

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
        var locations = server.Services.GetRequiredService<ICharacterLocationDomainService>();
        ValueTask<CharacterPositionState?> ReadSavedPositionAsync() =>
            locations.ReadAsync(selected.AccountId, selected.CharacterId, ct);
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
            await inventory.GrantToInventoryAsync(selected.AccountId, selected.CharacterId,
                [new(490002636, 4), new(10157966, 2)], "test", ct, mailOverflow: false);
        });
        for (var i = 0; i <= 40; i++)
        {
            clock.Now = CharacterizationHost.Now.AddSeconds(i * 30);
            await Mutate(async () => { await training.RecordOnlineAsync(selected, clock.Now, ct); });
        }

        var before = player.Frames.Count();
        await MoveAsync(player, 29, 1, ct);
        Assert.DoesNotContain(player.Frames.Skip(before), IsState);
        var home = Assert.IsType<CharacterPositionState>(await ReadSavedPositionAsync());
        Assert.Equal(2, home.TownId);
        await MoveAsync(player, 29, 0, ct);
        Assert.Equal(home, await ReadSavedPositionAsync());
        Assert.Equal((Age: 0, Experience: 0, Mood: 10, Points: 13, Coins: 6), ReadState(player.Frames.Last(IsState)));

        Assert.Equal(1, (await ActionAsync(player, 0x0352, WireClient.DStrings("Sea"), ct)).Body[0]);
        Assert.Equal(0, (await ActionAsync(player, 0x0352, WireClient.DStrings("Again"), ct)).Body[0]);
        await MoveAsync(player, 29, 1, ct);
        Assert.Equal(home, await ReadSavedPositionAsync());
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        Assert.Equal((1, 3, 10, 12, 5), ReadState(player.Frames.Last(IsState)));
        Assert.Equal(0, (await ActionAsync(player, 0x0356, [], ct)).Body[0]);
        for (var pulse = 0; pulse < 20; pulse++)
        {
            clock.Now = clock.Now.AddSeconds(30);
            await Mutate(async () => { await training.RecordOnlineAsync(selected, clock.Now, ct); });
        }
        Assert.Equal(1, (await ActionAsync(player, 0x0356, [], ct)).Body[0]);
        Assert.Equal(0, (await ActionAsync(player, 0x0356, [], ct)).Body[0]);
        Assert.Equal((1, 4, 10, 12, 5), ReadState(player.Frames.Last(IsState)));

        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Experience',90,'$.Mood',0);
            """, ct);
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Mood',1);
            """, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [0, 1], ct)).Body[0]);
        Assert.Equal((5, 100, 0, 9, 6), ReadState(player.Frames.Last(IsState)));

        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training
            SET progress=json_set(progress,'$.Experience',14,'$.Vacation',json('{"Score":1083,"Settled":true}'));
            """, ct);
        byte[] vacationSelection = [.. CharacterizationSteps.U32(6005), 0, 0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0];
        await player.SendAsync(0x0010, vacationSelection, ct);
        await player.FenceAsync(ct);
        var runs = server.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        var run = Assert.IsType<DungeonRunState>(runs.Find(selected.CharacterId));
        Assert.IsType<DungeonRunMode.AdventurerVacation>(run.Layout.Mode);
        Assert.Equal(new DungeonRunModeState.AdventurerVacation(), run.ModeState);
        await player.SendAsync(0x0025, new byte[8], ct);
        await player.FenceAsync(ct);
        await ReportAsync(player, 10, 0, 1, ct);
        await ReportAsync(player, 10, 0, 1, ct);
        await ReportAsync(player, 60, 0, 2, ct);
        Assert.Equal((14L, 4L, 4L), await StoredAsync(server, ct));
        Assert.Equal(10, Assert.IsType<DungeonRunModeState.AdventurerVacation>(runs.Find(selected.CharacterId)?.ModeState).Score);
        Assert.Null(Assert.Single(await server.QueryAsync(
            "SELECT json_type(progress, '$.Vacation') FROM event_adventurer_training;", ct))[0]);

        clock.Now = clock.Now.AddSeconds(11);
        // The second int in the final report is the displayed total, not a clock reading.
        var beforeFinal = player.Frames.Count();
        await ReportAsync(player, 60, 11000, 2, ct);
        Assert.Equal((14L, 4L, 4L), await StoredAsync(server, ct));
        Assert.Equal(0L, await MailedAsync(server, 10157967, "vacation", ct));
        var rollback = new IOException("Force the vacation reward transaction to roll back after staging.");
        Assert.Same(rollback, await Assert.ThrowsAsync<IOException>(() => Mutate(async () =>
        {
            Assert.True((await training.ScoreVacationAsync(selected, new(60, 70, 2), ct)).Success);
            throw rollback;
        })));
        Assert.False(Assert.IsType<DungeonRunModeState.AdventurerVacation>(runs.Find(selected.CharacterId)?.ModeState).Settled);
        Assert.Equal((14L, 4L, 4L), await StoredAsync(server, ct));
        Assert.Equal(0L, await MailedAsync(server, 10157967, "vacation", ct));
        await ReportAsync(player, 60, 70, 2, ct);
        Assert.Equal((3, 49, 6, 7, 5), ReadState(player.Frames.Last(IsState)));
        await ReportAsync(player, 60, 70, 2, ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeFinal), frame => frame.Is(1, 0x0355));
        Assert.Equal((49L, 7L, 5L), await StoredAsync(server, ct));
        Assert.Equal(1L, await MailedAsync(server, 10157967, "vacation", ct));
        Assert.Equal(new DungeonRunModeState.AdventurerVacation(70, clock.Now.ToUnixTimeMilliseconds(), true),
            runs.Find(selected.CharacterId)?.ModeState);

        var beforeReturn = player.Frames.Count();
        await player.SendAsync(0x002A, [], ct);
        await player.FenceAsync(ct);
        Assert.Equal((3, 49, 6, 7, 5), ReadState(Assert.Single(player.Frames.Skip(beforeReturn), IsState)));
        await MoveAsync(player, 29, 0, ct);
        await MoveAsync(player, 29, 1, ct);
        await player.SendAsync(0x000F, new byte[4], ct);
        await player.FenceAsync(ct);
        await player.SendAsync(0x0010, vacationSelection, ct);
        await player.FenceAsync(ct);
        var abandoned = runs.Find(selected.CharacterId);
        Assert.Equal(DungeonRunKind.AdventurerVacation, abandoned?.Layout.Mode.Kind);
        Assert.NotEqual(run.RunId, abandoned?.RunId);
        Assert.Equal(new DungeonRunModeState.AdventurerVacation(), abandoned?.ModeState);
        await player.SendAsync(0x002A, [], ct);
        await player.FenceAsync(ct);
        await ReportAsync(player, 60, 60, 2, ct);
        Assert.Equal(1L, await MailedAsync(server, 10157967, "vacation", ct));
        Assert.Equal((49L, 2L, 3L), await StoredAsync(server, ct));
        await MoveAsync(player, 29, 0, ct);
        await MoveAsync(player, 29, 1, ct);
        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Experience',147);
            """, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        Assert.Equal((6, 150, 9, 6, 2), ReadState(player.Frames.Last(IsState)));
        Assert.Equal(8L, await MailedAsync(server, 10157972, "growth", ct));
        await server.ExecuteSqlAsync("""
            UPDATE event_adventurer_training SET progress=json_set(progress,'$.Experience',2410);
            """, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        Assert.Equal((20, 2412, 10, 5, 1), ReadState(player.Frames.Last(IsState)));
        Assert.Equal(0, (await ActionAsync(player, 0x0353, [1, 0], ct)).Body[0]);
        var mail = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(DISTINCT m.message_id), SUM(a.gold_amount),
                MAX(CASE WHEN a.item_template_id=490002636 AND a.item_count=3 THEN a.attachment_id END),
                SUM(CASE WHEN a.item_template_id=10158047 THEN a.item_count ELSE 0 END)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'adventurer-training:%';
            """, ct));
        Assert.Equal(new object[] { 1L, 321L }, mail.Take(2));
        Assert.Equal(1L, mail[3]);
        var attachment = checked(0x40000000u + Convert.ToUInt32(mail[2]));
        Assert.Equal(1, (await ActionAsync(player, 0x005F, BitConverter.GetBytes(attachment), ct)).Body[0]);
        Assert.Equal(0, (await ActionAsync(player, 0x005F, BitConverter.GetBytes(attachment), ct)).Body[0]);
        Assert.Equal((2412L, 5L, 4L), await StoredAsync(server, ct));
        await MoveAsync(player, 2, 0, ct);
        Assert.Equal(1, (await ActionAsync(player, 0x0354, [], ct)).Body[0]);
        Assert.Equal((0, 0, 10, 5, 4), ReadState(player.Frames.Last(IsState)));
        var ending = new byte[] { 1, 0, 3, 0, 0, 0, (byte)'S', (byte)'e', (byte)'a' };
        Assert.True(player.Frames.Last(IsState).Body.EndsWith(ending));
        var secondRoundArrival = player.Frames.Count();
        await MoveAsync(player, 29, 0, ct);
        var secondRoundFrames = player.Frames.Skip(secondRoundArrival)
            .Where(frame => frame.Is(0, 0x0017) || IsState(frame)).ToArray();
        Assert.Collection(secondRoundFrames, AssertUnnamedSecondRound,
            frame => Assert.True(frame.Is(0, 0x0017)), AssertUnnamedSecondRound);
        Assert.Equal(1, (await ActionAsync(player, 0x0352, WireClient.DStrings("Bay"), ct)).Body[0]);
        var renamed = player.Frames.Last(IsState);
        Assert.Equal((1, 0, 10, 5, 4), ReadState(renamed));
        Assert.Equal(1, renamed.Body[0]);
        Assert.True(renamed.Body[5..8].SequenceEqual("Bay"u8));
        Assert.True(renamed.Body.EndsWith(ending));
        await MoveAsync(player, 29, 1, ct);
        byte[] purchase = [.. CharacterizationSteps.U32(10157957), .. CharacterizationSteps.U32(1),
            .. CharacterizationSteps.U32(175), .. CharacterizationSteps.U32(3094)];
        Assert.Equal(0, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        await Mutate(async () =>
        {
            var inventory = server.Services.GetRequiredService<IItemDeliveryDomainService>();
            await inventory.GrantToInventoryAsync(selected.AccountId, selected.CharacterId,
                [new(490002636, 7), new(10157966, 4)], "test", ct, mailOverflow: false);
        });
        Assert.Equal(1, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        Assert.Equal((0L, 5L, 0L), await StoredAsync(server, ct));
        Assert.Equal(0, (await ActionAsync(player, 0x0015, purchase, ct)).Body[0]);
        await MoveAsync(player, 2, 0, ct);
        Assert.Equal(0, (await ActionAsync(player, 0x0352, WireClient.DStrings("Outside"), ct)).Body[0]);

        await OpenRewardAsync(10157972);
        Assert.Equal(1L, (await StoredAsync(server, ct)).Coins);
        await OpenRewardAsync(10157967);
        await OpenRewardAsync(10158047);
        _ = await FindSlotAsync(10157999);
        var souvenir = await FindSlotAsync(10158026);
        var use = new byte[11];
        BinaryPrimitives.WriteInt16LittleEndian(use, checked((short)souvenir.Index));
        use[2] = (byte)souvenir.Space;
        BinaryPrimitives.WriteInt32LittleEndian(use.AsSpan(7), 10158026);
        Assert.Equal(1, (await ActionAsync(player, 0x002C, use, ct)).Body[0]);
        Assert.Equal(souvenir, await FindSlotAsync(10158026));
        Assert.Equal(0, (await ActionAsync(player, 0x002C, use, ct)).Body[0]);

        var beforeRelog = Assert.IsType<CharacterPositionState>(await ReadSavedPositionAsync());
        Assert.Equal(2, beforeRelog.TownId);
        await MoveAsync(player, 29, 0, ct);
        await MoveAsync(player, 29, 1, ct);
        await player.SendAsync(0x0007, [], ct);
        await player.ReadUntilAsync(frame => frame.Is(1, 0x0007), ct);
        await player.FenceAsync(ct);
        Assert.False(server.Services.GetRequiredService<ISelectedSessionDomainService>().IsInWorld(selected));
        Assert.Equal(beforeRelog, await ReadSavedPositionAsync());

        void AssertUnnamedSecondRound(WireFrame frame)
        {
            Assert.True(IsState(frame));
            Assert.Equal((0, 0, 10, 5, 4), ReadState(frame));
            Assert.Equal(1, frame.Body[0]);
            Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
            Assert.True(frame.Body.EndsWith(ending));
        }

        async Task OpenRewardAsync(int item)
        {
            var rows = await server.QueryAsync($"SELECT attachment_id FROM mailbox_attachments WHERE item_template_id={item} ORDER BY attachment_id LIMIT 1;", ct);
            var id = checked(0x40000000u + Convert.ToUInt32(Assert.Single(rows)[0]));
            Assert.Equal(1, (await ActionAsync(player, 0x005F, BitConverter.GetBytes(id), ct)).Body[0]);
            var reward = await FindSlotAsync(item);
            Assert.Equal(1, (await ActionAsync(player, 0x00A0, BitConverter.GetBytes(checked((short)reward.Index)), ct)).Body[0]);
        }

        async Task<GameSlot> FindSlotAsync(int item)
        {
            var inventory = server.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>();
            var found = await inventory.FindCarriedItemsAsync(selected.CharacterId, item, ct);
            return A21InventoryLayout.ToGameSlot(Assert.Single(found!).BusinessSlot!.Value);
        }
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

    private static async Task ReportAsync(WireClient player, int delta, int total, byte phase, CancellationToken ct)
    {
        await player.SendAsync(0x0355, [.. BitConverter.GetBytes(delta), .. BitConverter.GetBytes(total), 0, 0, 0, 0, phase], ct);
        await player.FenceAsync(ct);
    }

    private static async Task<long> MailedAsync(CharacterizationHost server, int item, string source, CancellationToken ct)
    {
        var row = Assert.Single(await server.QueryAsync($"""
            SELECT COALESCE(SUM(a.item_count), 0)
              FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
              WHERE m.delivery_key LIKE 'adventurer-training-{source}:%' AND a.item_template_id={item};
            """, ct));
        return Convert.ToInt64(row[0]);
    }

    private static async Task<(long Experience, long Points, long Coins)> StoredAsync(CharacterizationHost server, CancellationToken ct)
    {
        var row = Assert.Single(await server.QueryAsync("""
            SELECT json_extract(progress,'$.Experience'),json_extract(progress,'$.Points'),
                (SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND kind='template' AND id IN (490002636,10157966))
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
