using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class DailyChallengeCharacterizationTests
{
    [PvfFact]
    public async Task Combat_challenge_reports_count_once_per_current_day_settlement()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new ChallengeClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("combat-challenge", "combat", "Challenge", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={experience} WHERE character_id=1;", ct));
        Task AssignChallengesAsync() => server.ExecuteSqlAsync("""
            DELETE FROM character_daily_challenge_entries WHERE character_id=1 AND track_like_id IN (14697,14709);
            INSERT INTO character_daily_challenge_entries(character_id,group_index,entry_index,track_like_id,value_a,value_b)
            VALUES(1,0,98,14697,2,2),(1,0,99,14709,1,1);
            """, ct);
        await AssignChallengesAsync();
        var hits = Convert.FromHexString("210069390000");
        var combo = Convert.FromHexString("210075390000");
        async Task<uint> ReportAsync(byte[] request, ushort? replay = null)
        {
            await player.SendAsync(0x0021, request, ct, replaySequence: replay);
            var answer = await player.ReadUntilAsync(frame => frame.Is(1, 0x0021), ct);
            Assert.Equal(1, answer.Body[0]);
            return BinaryPrimitives.ReadUInt32LittleEndian(answer.Body[3..]);
        }
        async Task<byte> ClaimComboAsync()
        {
            await player.SendAsync(0x0022, Convert.FromHexString("22007539FFFF0100FFFF"), ct);
            return (await player.ReadUntilAsync(frame => frame.Is(1, 0x0022), ct)).Body[0];
        }

        Assert.Equal(2u, await ReportAsync(hits));
        Assert.Equal(0, await ClaimComboAsync());
        var preClearSequence = player.LastOutboundSequence;
        var runs = server.Services.GetRequiredService<IDungeonRunEntryDomainService>();
        var settlements = server.Services.GetRequiredService<IDungeonRunSettlementDomainService>();
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(33, 0, 1, 1, cell, cell, 4801, 9,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(4801) });
        var seed = new DungeonCellSeed(cell, 4801, 1, [], []);
        var runId = DungeonRunId.New();
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
            ValueTask.FromResult(runs.PreparePartyEntry([new(new(1), new(1), 0, true)], layout, 0, seed, runId, clock.GetUtcNow()))));
        await TestGameplay.RunAsync(server.Services, () =>
        {
            Assert.NotNull(settlements.TryOpenClear(new(1), runId, 0));
            return Task.CompletedTask;
        });
        Assert.Equal(2u, await ReportAsync(hits));
        var kingRelicResult = Convert.FromHexString("0000000101000000000032320200000001000000000000002E6E0000302000002E6E0000483D0000090000000000000000EA8508F3");
        await player.SendAsync(0x002E, kingRelicResult, ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0023), ct);
        var run = server.Services.GetRequiredService<IDungeonRunQueryDomainService>().Find(new CharacterId(1));
        Assert.True(run?.IsSettled);

        Assert.Equal(2u, await ReportAsync(hits, preClearSequence));
        Assert.Equal(2u, await ReportAsync([.. hits[..5], 1]));
        Assert.Equal(2u, await ReportAsync([.. hits[..4], 1, 0]));
        Assert.Equal(1u, await ReportAsync(hits));
        Assert.Equal(0u, await ReportAsync(combo));
        Assert.Equal(1u, await ReportAsync(hits));
        Assert.Equal(0u, await ReportAsync(combo));
        Assert.Equal(1, await ClaimComboAsync());
        Assert.Equal(0, await ClaimComboAsync());
        Assert.Equal(1, await ReadAsync(server, """
            SELECT COALESCE(SUM(count),0) FROM item_slots
            WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND id=10099414;
            """, ct));

        clock.Now = new DateTimeOffset(2026, 8, 13, 22, 0, 0, TimeSpan.Zero);
        await server.Services.GetRequiredService<SelectedSessionRefreshService>().RefreshAsync(ct);
        await AssignChallengesAsync();
        Assert.Equal(2u, await ReportAsync(hits));
        Assert.Equal(1u, await ReportAsync(combo));
    }

    [PvfFact]
    public async Task First_awakening_requires_a_committed_cost_in_the_current_run_and_counts_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var player = await server.EnterWorldAsync("awakening-challenge", "awakening", "Challenge", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={experience}, grow_type=33 WHERE character_id=1;", ct));
        await server.ExecuteSqlAsync("""
            DELETE FROM character_daily_challenge_entries WHERE character_id=1 AND track_like_id IN (14676,14683);
            INSERT INTO character_daily_challenge_entries(character_id,group_index,entry_index,track_like_id,value_a,value_b)
            VALUES(1,0,98,14676,20,20),(1,0,99,14683,6,6);
            """, ct);
        var runs = server.Services.GetRequiredService<IDungeonRunEntryDomainService>();
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(1502, 0, 1, 1, cell, cell, 7101, 9,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(7101) });
        var seed = new DungeonCellSeed(cell, 7101, 1, [new(1, new(123, 1, 0), false, false, [])], []);
        var runId = DungeonRunId.New();
        var grant = await TestGameplay.RunAsync(server.Services, async () =>
        {
            var cubes = await TestUseCase.RunAsync(server.Services, async () =>
            {
                runs.PreparePartyEntry([new(new(1), new(1), 0, true)], layout, 0, seed, runId, CharacterizationHost.Now);
                var items = server.Services.GetRequiredService<IItemGrantDomainService>();
                var cube = await server.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(3037, ct);
                Assert.NotNull(cube);
                await items.PutNewAsync(ContainerId.ForCharacter(new(1), InventoryContainerType.Main), 122,
                    new ItemSnapshot { ItemId = 3037, LegacyKind = cube.ItemKind, Type = cube.Traits, Count = 6, IsPile = true }, ct);
                return await items.GrantAllPersistentAsync(new(1), 3037, 30, ct);
            });
            Assert.NotNull(runs.TryMarkParticipantReady(new(1), runId, 0));
            return cubes;
        });

        var dungeon = server.Services.GetRequiredService<IDungeonRunQueryDomainService>().Find(new CharacterId(1));
        Assert.NotNull(dungeon);
        Assert.Contains(new CharacterId(1), dungeon.ReadyParticipants);
        Assert.False(dungeon.ClearOpen);
        var catalog = server.Services.GetRequiredService<ISkillRuleDefinitionSource>().Get(0);
        Assert.Equal(5, catalog.Skills[86].FixedColorlessCubeCost);
        Assert.Contains(catalog.FreeGrants, entry => entry.SkillId == 86 && entry.GrowType == 1 && entry.Awakening == 1 && entry.IsAwakeningSkill);
        var awakeningRules = server.Services.GetRequiredService<DailyChallengeRuleService>();
        Assert.True(awakeningRules.CanOfferFirstAwakening(new(0, 1)));
        Assert.False(awakeningRules.CanOfferFirstAwakening(new(9)));
        Assert.False(awakeningRules.CanOfferFirstAwakening(new(10)));
        var skills = server.Services.GetRequiredService<ICharacterSkillStateDomainService>();
        var facts = await skills.ReadAsync(new(1), ct);
        Assert.NotNull(facts);
        var build = (await skills.BuildsAsync(new(1), ct)).Active.Value;
        Assert.DoesNotContain(Assert.Single(facts.Pages, page => page.PageIndex == build).Skills, skill => skill.SkillId == 86);
        var pay = Convert.FromHexString("000102006601DD0B0000050000000000000001");
        var ordinaryCost = Convert.FromHexString("000102006601DD0B0000020000000000000001");
        var cubeSlot = A21InventoryLayout.ToGameSlot(Assert.Single(grant.Items).Slot);
        foreach (var request in new[] { pay, ordinaryCost })
        {
            request[0] = (byte)cubeSlot.Space;
            BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(4), checked((ushort)cubeSlot.Index));
        }
        var awakening = Convert.FromHexString("005600CF2E561300007DB7851E");
        var ordinary = Convert.FromHexString("0049008D715B340000D1036FDC");
        var trigger = Convert.FromHexString("21005B390000");
        const string remaining = "SELECT value_b FROM character_daily_challenge_entries WHERE character_id=1 AND track_like_id=14683;";
        const string cubeChallenge = "SELECT value_b FROM character_daily_challenge_entries WHERE character_id=1 AND track_like_id=14676;";
        var materialSlotCost = Convert.FromHexString("000102007A00DD0B0000020000000000000001");
        await player.SendAsync(0x0012, materialSlotCost, ct);
        await player.SendAsync(0x0026, ordinary, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        for (var attempt = 0; attempt < 20 && await ReadAsync(server, cubeChallenge, ct) == 20; attempt++)
            await Task.Delay(50, ct);
        Assert.Equal(19, await ReadAsync(server, cubeChallenge, ct));
        await player.SendAsync(0x0021, trigger, ct);
        await player.SendAsync(0x0026, awakening, ct);
        await player.SendAsync(0x0012, ordinaryCost, ct);
        await player.SendAsync(0x0026, ordinary, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        await player.SendAsync(0x0012, ordinaryCost, ct);
        await player.SendAsync(0x0026, awakening, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        await player.SendAsync(0x0012, pay, ct);
        await player.SendAsync(0x0026, awakening, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        await player.FenceAsync(ct);
        Assert.Equal(6, await ReadAsync(server, remaining, ct));

        await server.ExecuteSqlAsync($"""
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level,extra_values)
            VALUES(1,'pve',{build},300,86,1,X'');
            """, ct);
        await player.SendAsync(0x0012, ordinaryCost, ct);
        await player.SendAsync(0x0026, awakening, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        await player.FenceAsync(ct);
        Assert.Equal(6, await ReadAsync(server, remaining, ct));
        await player.SendAsync(0x0012, pay, ct);
        await player.SendAsync(0x0026, awakening, ct);
        var castSequence = player.LastOutboundSequence;
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0012), ct)).Body[0]);
        for (var attempt = 0; attempt < 20 && await ReadAsync(server, remaining, ct) == 6; attempt++)
            await Task.Delay(50, ct);
        Assert.Equal(5, await ReadAsync(server, remaining, ct));
        await player.SendAsync(0x0026, awakening, ct, replaySequence: castSequence);
        await player.SendAsync(0x0026, awakening, ct);
        await player.SendAsync(0x0021, trigger, ct);
        await player.FenceAsync(ct);
        Assert.Equal(5, await ReadAsync(server, remaining, ct));
    }

    [PvfFact]
    public async Task Generated_ancient_entries_advance_once_and_require_individual_claims_for_group_reward()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new ChallengeClock();
        var failDelivery = 0;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Decorate = services => services.Decorate<IItemDeliveryDomainService>((_, inner) =>
                new RejectChallengeDelivery(inner, () => Volatile.Read(ref failDelivery) != 0))
        }, ct);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(85);
        using var player = await server.EnterWorldAsync("daily-challenge", "daily-challenge", "Challenge", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=85, exp={experience} WHERE character_id=1;", ct));
        Assert.Equal(85, await ReadAsync(server, "SELECT level FROM characters WHERE character_id=1;", ct));
        var definition = await server.Services.GetRequiredService<IQuestDefinitionDomainService>().FindAsync(14755, ct);
        Assert.NotNull(definition);
        Assert.Equal(QuestGrade.Challenge, definition.Grade);
        Assert.True(definition.RequiredLevel?.Includes(85));
        var groups = await server.Services.GetRequiredService<IDailyActivityDefinitionSource>().GetAllAsync(ct);
        var candidateIds = groups.SelectMany(group => group.Slots).SelectMany(slot => slot.QuestIds).Distinct().ToArray();
        Assert.Equal(201, candidateIds.Length);
        var questContent = server.Services.GetRequiredService<IQuestContentRuleService>();
        foreach (var questId in candidateIds)
        {
            var candidate = await questContent.FindAsync(questId, ct);
            Assert.True(candidate is { Grade: QuestGrade.Challenge, RequiredLevel: not null }, $"Candidate {questId} needs its challenge definition and level band.");
            Assert.True(DailyChallengeRuleService.TargetFor(candidate) > 0, $"Candidate {questId} needs a progress target.");
        }
        Assert.Equal(7, groups[2].Slots.Count);
        Assert.Equal(14755, Assert.Single(groups[2].Slots[0].QuestIds));
        Assert.Equal(4, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=1;", ct));
        Assert.Equal(7, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=2;", ct));
        Assert.Equal(7, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=3;", ct));
        Assert.Equal(8, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=4;", ct));

        var trigger = new byte[] { 0x21, 0, 0, 0, 0x10, 0 };
        BinaryPrimitives.WriteUInt16LittleEndian(trigger.AsSpan(2), 14755);
        await player.SendAsync(0x0021, trigger, ct);
        var echo = await player.ReadUntilAsync(frame => frame.Is(1, 0x0021), ct);
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(echo.Body[3..]));

        var events = server.Services.GetRequiredService<IEventService>();
        var clear = new DungeonClearSettled(new AccountId(1), new CharacterId(1), new DungeonRunId(Guid.NewGuid()), 5040,
            DungeonDifficulty.Normal, DungeonRunKind.Ordinary, 60, CharacterizationHost.Now)
        {
            ClearOpen = true, ClearedAt = CharacterizationHost.Now, Participated = true, Awarded = true,
            PartySize = 1, ElapsedSeconds = 80, ClientRankPoint = 100,
        };
        Task RecordAsync(DungeonClearSettled fact) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () => events.EnqueueAsync(fact, ct)));
        await RecordAsync(clear);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0286), ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0287), ct);
        await RecordAsync(clear);
        for (var index = 1; index < 4; index++)
        {
            await RecordAsync(clear with { RunId = new DungeonRunId(Guid.NewGuid()), DungeonId = 5040 + index });
            await player.ReadUntilAsync(frame => frame.Is(0, 0x0287), ct);
        }
        Assert.Equal(4, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=2 AND value_b=0;", ct));
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=3 AND value_b=0;", ct));

        async Task<byte[]> ClaimGroupAsync(byte group = 2)
        {
            await player.SendAsync(0x02BC, [group, 0, 0, 0], ct);
            return (await player.ReadUntilAsync(frame => frame.Is(1, 0x02BC), ct)).Body.ToArray();
        }
        async Task<byte> ClaimEntryAsync(ushort quest)
        {
            var body = Convert.FromHexString("22000000FFFF0100FFFF");
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), quest);
            await player.SendAsync(0x0022, body, ct);
            var answer = await player.ReadUntilAsync(frame => frame.Is(1, 0x0022), ct);
            return answer.Body[0];
        }

        Assert.Equal(new byte[] { 0, 0 }, await ClaimGroupAsync());
        Assert.Equal(0, await ClaimEntryAsync(14759));
        for (ushort quest = 14755; quest <= 14758; quest++)
            Assert.Equal(1, await ClaimEntryAsync(quest));
        Assert.Equal(0, await ClaimEntryAsync(14755));
        Volatile.Write(ref failDelivery, 1);
        Assert.Equal(new byte[] { 0, 0 }, await ClaimGroupAsync());
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenges WHERE character_id=1 AND group_index=2 AND claimed_at IS NOT NULL;", ct));
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND id=10000204;", ct));
        Volatile.Write(ref failDelivery, 0);
        Assert.Equal(Convert.FromHexString("010200000000000000"), await ClaimGroupAsync());
        Assert.Equal(new byte[] { 0, 0 }, await ClaimGroupAsync());
        Assert.Equal(4, await ReadAsync(server, "SELECT COUNT(*) FROM character_invisible_flags WHERE character_id=1 AND slot_index BETWEEN 14755 AND 14761 AND flag_value=1;", ct));
        Assert.Equal(1, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenges WHERE character_id=1 AND group_index=2 AND claimed_at IS NOT NULL;", ct));
        Assert.Equal(5, await ReadAsync(server, "SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND id=10000204;", ct));

        // The collection group derives progress from real items and consumes the submitted material.
        Assert.Equal(0, await ClaimEntryAsync(14732));
        var grant = server.Services.GetRequiredService<IItemGrantDomainService>();
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
            grant.GrantAllPersistentAsync(new(1), 3309, 9, ct)));
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0286), ct);
        Assert.Equal(0, await ReadAsync(server, "SELECT value_b FROM character_daily_challenge_entries WHERE character_id=1 AND track_like_id=14732;", ct));
        Assert.Equal(1, await ClaimEntryAsync(14732));
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND id=3309;", ct));
        Assert.Equal(new byte[] { 0, 0 }, await ClaimGroupAsync(4));

        await player.FenceAsync(ct);
        clock.Now = new DateTimeOffset(2026, 8, 13, 22, 0, 0, TimeSpan.Zero);
        await server.Services.GetRequiredService<SelectedSessionRefreshService>().RefreshAsync(ct);
        var reset = await player.ReadUntilAsync(frame => frame.Is(0, 0x0286), ct);
        Assert.Equal(new byte[5], reset.Body[^5..].ToArray());
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM character_invisible_flags WHERE character_id=1 AND slot_index BETWEEN 14755 AND 14761;", ct));
        Assert.Equal(0, await ReadAsync(server, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=1 AND group_index=2 AND value_b=0;", ct));
        Assert.Equal(new byte[] { 0, 0 }, await ClaimGroupAsync());
    }

    private sealed class ChallengeClock : TimeProvider
    {
        private long ticks = CharacterizationHost.Now.UtcTicks;
        public DateTimeOffset Now { set => Interlocked.Exchange(ref ticks, value.UtcTicks); }
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
    }

    private sealed class RejectChallengeDelivery(IItemDeliveryDomainService inner, Func<bool> shouldFail) : IItemDeliveryDomainService
    {
        public ValueTask<long> PendingQuantityAsync(CharacterId character, int itemId, CancellationToken ct) =>
            inner.PendingQuantityAsync(character, itemId, ct);

        public ValueTask<ItemDeliveryReceipt> GrantToInventoryAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct, bool mailOverflow, ItemDeliveryOptions? options = null) =>
            DeliverAsync(account, character, grants, source, ct, mailOverflow, options);

        public ValueTask<ItemDeliveryReceipt> GrantByMailAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string subject, CancellationToken ct, ItemDeliveryOptions? options = null) =>
            DeliverAsync(account, character, grants, subject, ct, null, options);

        private async ValueTask<ItemDeliveryReceipt> DeliverAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct, bool? mailOverflow,
            ItemDeliveryOptions? options = null)
        {
            var receipt = mailOverflow is { } overflow
                ? await inner.GrantToInventoryAsync(account, character, grants, source, ct, overflow, options)
                : await inner.GrantByMailAsync(account, character, grants, source, ct, options);
            if (source == "daily-challenge" && shouldFail())
                throw new ContainerAdditionException(ContainerAdditionFailure.NoRoom);
            return receipt;
        }
    }

    private static async Task<long> ReadAsync(CharacterizationHost server, string sql, CancellationToken ct)
    {
        await using var connection = new SqliteConnection($"Data Source={server.DatabasePath};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)(await command.ExecuteScalarAsync(ct) ?? throw new InvalidDataException("Missing test result."));
    }
}
