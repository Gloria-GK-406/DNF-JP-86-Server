using System.Buffers.Binary;
using System.Net;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.FourDayChallenge;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class FourDayChallengeTests
{
    [Fact]
    public async Task Gm_enable_presets_28_days_and_starts_a_fresh_season_without_retracting_mail()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IFourDayChallengeDefinitionSource, FixtureRewards>();
        });
        await server.SeedPlayerAsync();
        var start = server.Now;
        var initial = await ReadActivityAsync();
        Assert.Equal(28, initial.DefaultNewSeasonDurationDays);
        Assert.Null(initial.StartsAt);
        await Change(new(220, initial.Revision, "enable", StartsAt: start), HttpStatusCode.BadRequest);
        await Change(new(220, initial.Revision, "enable", StartsAt: start, EndsAt: start.AddDays(29)), HttpStatusCode.BadRequest);
        Assert.Equal(initial.Revision, (await ReadActivityAsync()).Revision);

        await Change(new(220, initial.Revision, "enable"));
        var first = await ReadActivityAsync();
        Assert.True(first.Enabled);
        Assert.Equal(start, first.StartsAt);
        Assert.Equal(start.AddDays(28), first.EndsAt);
        Assert.NotEqual(initial.SeasonId, first.SeasonId);
        await server.SelectCharacterAsync();
        Assert.True(await server.SendFourDaySelectAsync(1));
        Assert.True(await server.RecordFourDayClearAsync(Guid.NewGuid(), dungeon: 1));
        Assert.True(await server.RecordFourDayClearAsync(Guid.NewGuid(), dungeon: 1));
        Assert.True(await server.SendFourDayRewardAsync(1));
        Assert.Equal((1, 0, 0, 1u), server.LastFourDayFrame());
        Assert.Equal(1, await server.FourDayRewardMailCountAsync(1));

        await Change(new(220, first.Revision, "enable"), HttpStatusCode.BadRequest);
        Assert.Equal(first.SeasonId, (await ReadActivityAsync()).SeasonId);
        await Change(new(220, first.Revision, "disable"));
        var disabled = await ReadActivityAsync();
        Assert.False(disabled.Enabled);
        Assert.Equal(first.SeasonId, disabled.SeasonId);
        server.Now = start.AddHours(1);
        await Change(new(220, disabled.Revision, "enable", StartsAt: server.Now, EndsAt: server.Now.AddDays(12)));
        var second = await ReadActivityAsync();
        Assert.True(second.Enabled);
        Assert.NotEqual(first.SeasonId, second.SeasonId);
        Assert.Equal(server.Now, second.StartsAt);
        Assert.Equal(server.Now.AddDays(12), second.EndsAt);
        Assert.True(await server.SendFourDayRewardAsync(null));
        Assert.Equal((0, 0, 0, 0u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDaySelectAsync(1));
        Assert.Equal((0, 1, 0, 0u), server.LastFourDayFrame());
        Assert.Equal(1, await server.FourDayRewardMailCountAsync(1));

        async Task<ManagedEventEntry> ReadActivityAsync() => Assert.Single((await server.ListAsGmAsync()).Entries, row => row.EventId == 220);

        async Task Change(EventChange change, HttpStatusCode? expectedStatus = null)
        {
            using var response = await server.ChangeAsGmAsync(change);
            if (expectedStatus is { } status)
                Assert.Equal(status, response.StatusCode);
            else
                Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Native_selection_and_claim_share_account_progress_across_rounds_and_pay_only_once()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IFourDayChallengeDefinitionSource, FixtureRewards>();
        });
        await server.SeedPlayerAsync();
        var start = server.Now;
        var disabled = Assert.Single((await server.ListAsGmAsync()).Entries, entry => entry.EventId == 220);
        Assert.False(disabled.Enabled);
        await Change(new(220, 0, "configure", "四天一挑战", "四天一挑战", "", "", "", start, start.AddDays(28)));
        await Change(new(220, 1, "enable"));
        await server.SelectCharacterAsync();
        var calendar = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
        Assert.Equal("choice and focus event/0/0", Assert.Single(calendar.Information, row => row.EventId == 220).LinkKey);
        Assert.Equal((0, 0, 0, 0u), server.LastFourDayFrame());
        Assert.False(await server.SendFourDaySelectAsync(2, stale: true));
        Assert.Equal((0, 0, 0, 0u), await server.SelectAlternateFourDayCharacterAsync(firstSelection: 1));
        Assert.Equal((0, 1, 0, 0u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDaySelectAsync(2));
        Assert.Equal((0, 1, 0, 0u), server.LastFourDayFrame());

        var run = Guid.NewGuid();
        await server.RecordFourDayClearAsync(run, dungeon: 2);
        await server.RecordFourDayClearAsync(run, dungeon: 1);
        await server.RecordFourDayClearAsync(run, dungeon: 1);
        Assert.True(await server.SendFourDayRewardAsync(null));
        Assert.Equal((0, 1, 1, 0u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDayRewardAsync(1));
        Assert.Equal((0, 1, 1, 0u), server.LastFourDayFrame());

        await server.SettleClearAsync();
        Assert.False(await server.SendFourDayRewardAsync(1, stale: true));
        await server.RollBackFourDayClaimAsync(1);
        Assert.True(await server.SendFourDayRewardAsync(null));
        Assert.Equal((0, 1, 2, 0u), server.LastFourDayFrame());
        Assert.Equal(0, await server.FourDayRewardMailCountAsync(49));
        Assert.True(await server.SendFourDayRewardAsync(1));
        Assert.Equal((1, 0, 0, 1u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDayRewardAsync(1));
        Assert.Equal((1, 0, 0, 1u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDaySelectAsync(2));
        Assert.Equal((1, 0, 0, 1u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDayRewardAsync(null));
        Assert.Equal((1, 0, 0, 1u), server.LastFourDayFrame());
        Assert.Equal((byte?)1, (await server.FourDayStateAsync(new(1)))?.Progress.Selected);
        Assert.Equal(1, await server.FourDayRewardMailCountAsync(49));
        Assert.Equal((byte?)0, (await server.FourDayStateAsync(new(2)))?.Progress.Selected);

        for (var round = 1; round <= 3; round++)
        {
            server.Now = start.AddDays(round * 4);
            Assert.True(await server.SendFourDayRewardAsync(null));
            Assert.Equal(0, server.LastFourDayFrame().SelectionLocked);
            Assert.Equal(0, server.LastFourDayFrame().Selected);
            Assert.True(await server.SendFourDaySelectAsync(1));
            Assert.Equal(0, server.LastFourDayFrame().Selected);
            var selection = (byte)(round == 3 ? 5 : round + 1);
            Assert.True(await server.SendFourDaySelectAsync(selection));
            await server.RecordFourDayExperienceAsync(1_000);
            if (selection < 5)
            {
                Assert.True(await server.SendFourDayRewardAsync(null));
                Assert.Equal(0, server.LastFourDayFrame().Progress);
                await server.RecordFourDayClearAsync(Guid.NewGuid(), dungeon: 1);
                await server.RecordFourDayClearAsync(Guid.NewGuid(), dungeon: 1);
            }
            if (round != 3) Assert.True(await server.SendFourDayRewardAsync(selection));
        }
        Assert.True(await server.SendFourDayRewardAsync(8));
        Assert.Equal((0, 5, 100, 7u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDayRewardAsync(5));
        Assert.True(await server.SendFourDayRewardAsync(8));
        Assert.True(await server.SendFourDayRewardAsync(8));
        Assert.Equal((1, 0, 0, 0x97u), server.LastFourDayFrame());
        Assert.Equal(5, await server.FourDayRewardMailCountAsync(49));
        server.Now = start.AddDays(28);
        Assert.False(await server.SendFourDayRewardAsync(null));

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Ordinary_clear_experience_at_level_cap_unlocks_the_shared_reward()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IFourDayChallengeDefinitionSource, FixtureRewards>();
        });
        await server.SeedPlayerAsync();
        var start = server.Now;
        using var configure = await server.ChangeAsGmAsync(new(220, 0, "configure",
            "Four-day challenge", "Four-day challenge", "", "", "", start, start.AddDays(28)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using var enable = await server.ChangeAsGmAsync(new(220, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());

        await server.SelectCharacterAsync();
        await server.SelectAlternateFourDayCharacterAsync(firstSelection: 5);
        Assert.Equal((0, 5, 0, 0u), server.LastFourDayFrame());

        await server.SendClearResultAsync();
        Assert.True(await server.SendFourDayRewardAsync(null));
        Assert.Equal((0, 5, 100, 0u), server.LastFourDayFrame());
        Assert.True(await server.SendFourDayRewardAsync(5));
        Assert.Equal((1, 0, 0, 16u), server.LastFourDayFrame());
        Assert.Equal(1, await server.FourDayRewardMailCountAsync(49));
        Assert.Equal(0, await server.FourDayRewardMailCountAsync(1));
    }

    [Fact]
    public void Decoders_accept_only_native_shapes_used_by_the_first_version()
    {
        var select = new FourDaySelectDecoder();
        var reward = new FourDayRewardDecoder();
        var metadata = new GameMessageMetadata(1, 0x02CE, 0, 1);
        Assert.IsType<FourDaySelectRequest>(select.Decode(metadata, [7]));
        Assert.Null(select.Decode(metadata, [0]));
        Assert.Null(select.Decode(metadata, [1, 2]));
        Assert.Null(Assert.IsType<FourDayRewardRequest>(reward.Decode(metadata, [0])).RewardId);
        Assert.Equal((byte)11, Assert.IsType<FourDayRewardRequest>(reward.Decode(metadata, [1, 11])).RewardId);
        Assert.Null(reward.Decode(metadata, [1, 12]));
        Assert.Null(reward.Decode(metadata, [2, 1]));
    }

    private sealed class FixtureRewards : IFourDayChallengeDefinitionSource
    {
        public ValueTask<FourDayChallengeReward[]> ReadAsync(CancellationToken ct) => ValueTask.FromResult(
            Enumerable.Range(1, 11).Select(id => new FourDayChallengeReward((byte)id,
                id <= 4 ? FourDayChallengeKind.RecommendedClears : id <= 7 ? FourDayChallengeKind.EarnedExperience : FourDayChallengeKind.Cumulative,
                id <= 4 ? 2 : id <= 7 ? 100 : id - 4, 3, 1)).ToArray());
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal async Task<(int SelectionLocked, int Selected, int Progress, uint Claimed)> SelectAlternateFourDayCharacterAsync(byte firstSelection)
    {
        var before = LastFourDayFrame();
        Assert.True(await SendFourDaySelectAsync(firstSelection));
        await host.ExecuteAsync("""
            INSERT INTO characters(character_id,account_id,name,name_bytes,slot_index,job,grow_type,level,exp)
            SELECT 49,account_id,'alternate',X'416C74',4,job,grow_type,level,exp FROM characters WHERE character_id=1;
            """);
        GmTestPlayers.Cleanup(host, Session);
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        session = GmTestPlayers.Publish(host, user!, 1, 49, TownPort);
        Assert.True(await SendFourDayRewardAsync(null));
        return before;
    }

    internal (int SelectionLocked, int Selected, int Progress, uint Claimed) LastFourDayFrame()
    {
        var frame = SelectedFrames.Last(bytes => bytes[0] == 0 && Opcode(bytes) == 0x029E);
        var body = frame.AsSpan(15);
        Assert.Equal(19, body.Length);
        return (body[0], body[1], BinaryPrimitives.ReadInt32LittleEndian(body[2..]), BinaryPrimitives.ReadUInt32LittleEndian(body[6..]));
    }

    internal Task<bool> SendFourDaySelectAsync(byte id, bool stale = false) => Get<ICommandBus>().SendAsync(
        new FourDaySelectCommand(new(Connection), new(ChallengeMetadata(0x02CE, stale), id))).AsTask();

    internal Task<bool> SendFourDayRewardAsync(byte? id, bool stale = false) => Get<ICommandBus>().SendAsync(
        new FourDayRewardCommand(new(Connection), new(ChallengeMetadata(0x02CF, stale), id))).AsTask();

    private static GameMessageMetadata ChallengeMetadata(ushort type, bool stale) =>
        new(1, type, 0, 1) { InboundOrdinal = 1, SequenceIsFresh = !stale };

    internal Task<bool> RecordFourDayClearAsync(Guid runId, int dungeon) => WriteAsync(() =>
        Get<IFourDayChallengeDomainService>().RecordClearAsync(new(1), runId, dungeon, 86, Now, default));

    internal Task<bool> RecordFourDayExperienceAsync(uint amount) => WriteAsync(async () =>
    {
        await Get<IFourDayChallengeDomainService>().RecordExperienceAsync(new(1), amount, Now, default);
        return true;
    });

    internal async Task RollBackFourDayClaimAsync(byte id)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => WriteAsync<bool>(async () =>
        {
            await Get<IFourDayChallengeDomainService>().ClaimAsync(new(1), new(49), id, Now, default);
            throw new InvalidOperationException("Rollback the claim and its mail.");
        }));
    }

    internal ValueTask<FourDayChallengeSnapshot?> FourDayStateAsync(AccountId account) =>
        Get<IFourDayChallengeDomainService>().StateAsync(account, Now, default);

    internal async Task<int> FourDayRewardMailCountAsync(int character) =>
        (await Get<IMailboxQueryDomainService>().ReadStorageAsync(new CharacterId(character))).TotalCount;
}
