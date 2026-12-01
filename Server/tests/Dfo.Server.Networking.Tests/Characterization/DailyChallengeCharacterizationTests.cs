using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class DailyChallengeCharacterizationTests
{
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
        var clear = new DailyChallengeDungeonSettled(new CharacterId(1), Guid.NewGuid(), 5040, 0,
            CharacterizationHost.Now, 80, 1, 100, false, false);
        Task RecordAsync(DailyChallengeDungeonSettled fact) =>
            TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () => events.EnqueueAsync(fact, ct)));
        await RecordAsync(clear);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0286), ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0287), ct);
        await RecordAsync(clear);
        for (var index = 1; index < 4; index++)
        {
            await RecordAsync(clear with { RunId = Guid.NewGuid(), DungeonId = 5040 + index });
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

        public async ValueTask<ItemDeliveryReceipt> DeliverAsync(AccountId account, CharacterId character,
            IReadOnlyList<ItemDeliveryGrant> grants, string source, CancellationToken ct, ItemDeliveryMode mode,
            ItemDeliveryOptions? options = null)
        {
            var receipt = await inner.DeliverAsync(account, character, grants, source, ct, mode, options);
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
