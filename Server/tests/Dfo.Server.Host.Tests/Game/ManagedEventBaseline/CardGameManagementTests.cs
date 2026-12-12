using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.CardGame;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class CardGameManagementTests
{
    [Fact]
    public async Task Game_day_refresh_replaces_daily_progress_and_keeps_claimed_season_rewards()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<ICardGameDefinitionSource, CardContent>();
        });
        await host.SeedPlayerAsync();
        await host.SelectCharacterAsync();
        using (var setup = await host.ChangeAsGmAsync(new(2311, 0, "configure", "卡牌对局", "对局", "", "", "",
            host.Now.AddHours(-1), host.Now.AddDays(2))))
            Assert.True(setup.IsSuccessStatusCode, await setup.Content.ReadAsStringAsync());
        using (var enable = await host.ChangeAsGmAsync(new(2311, 1, "enable")))
            Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());

        var status = await host.RefreshCardGameNextDayAsync();

        Assert.Equal(new[] { 0, 0, 0, 0, 0 }, status.Progress.Attempts);
        Assert.Equal(0, status.Progress.Compounds);
        Assert.Equal(8, status.Progress.SpecialWins);
        Assert.Equal(new byte[] { 0, 2 }, status.RewardFlags);
    }

    [Fact]
    public async Task Each_switch_projects_its_own_event_and_shared_npc_is_removed_after_both_close()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<ICardGameDefinitionSource, CardContent>();
            services.AddSingleton<ITownDefinitionSource, ManagedEventBaselineHost.DarkCitySeriaRoomTown>();
        });
        await host.SeedPlayerAsync();
        await host.SelectCharacterAsync();
        host.StandInDarkCitySeriaRoom();
        Assert.DoesNotContain(host.SelectedMessages, frame => frame is ActivityNpcDisplayMessage
            { Placement.Position.NpcId: 20137 } or CardGameStatusMessage);

        await Change(new(2311, 0, "configure", "卡牌对局", "对局", "", "", "", host.Now.AddHours(-1), host.Now.AddHours(1)));
        await Change(new(2312, 0, "configure", "卡牌合成", "合成", "", "", "", host.Now.AddHours(-1), host.Now.AddHours(1)));
        await Change(new(2312, 1, "enable"));
        Assert.True(Npc().Visible);
        Assert.Equal(new[] { 2312 }, CardEvents());
        Assert.DoesNotContain(host.SelectedMessages, frame => frame is CardGameStatusMessage);

        await Change(new(2311, 1, "enable"));
        Assert.True(Npc().Visible);
        Assert.Equal(new[] { 2311, 2312 }, CardEvents());
        Assert.Single(host.SelectedMessages.OfType<CardGameStatusMessage>());

        await Change(new(2312, 2, "disable"));
        Assert.True(Npc().Visible);
        Assert.Equal(new[] { 2311 }, CardEvents());

        await Change(new(2311, 2, "disable"));
        Assert.False(Npc().Visible);
        Assert.Empty(CardEvents());
        Assert.DoesNotContain(host.SelectedMessages, frame => frame is CardGameStatusMessage);

        ActivityNpcDisplayMessage Npc()
        {
            var updates = host.SelectedMessages.OfType<ActivityNpcDisplayMessage>()
                .Where(row => row.Placement.Position.NpcId == 20137).ToArray();
            Assert.NotEmpty(updates);
            Assert.Equal(updates[^1].Visible ? new[] { false, true } : new[] { false }, updates.Select(row => row.Visible));
            return updates[^1];
        }
        int[] CardEvents() => Assert.Single(host.SelectedMessages.OfType<EventInformationMessage>()).Information
            .Where(x => x.EventId is 2311 or 2312).Select(x => x.EventId).Order().ToArray();
        async Task Change(EventChange change)
        {
            using var response = await host.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await host.DrainConfigurationRefreshAsync());
        }
    }

    private sealed class CardContent : ICardGameDefinitionSource
    {
        public CardGameDefinition Read() => new(new Dictionary<int, EventPlayingCard>(), [], [],
            [new(CardGameRewardKind.Compound, -1, 1, 490000604, 1), new(CardGameRewardKind.Special, -1, 8, 490000613, 1)]);
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    /// <summary>Dark City with only Seria's room, whose map places no NPC, so event NPCs there are never content-placed.</summary>
    internal sealed class DarkCitySeriaRoomTown : ITownDefinitionSource
    {
        private static readonly TownDefinition DarkCity = new(2, "Underfoot", [new(0, "Gate", TownAreaKind.Gate, 474, 234)]);

        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([DarkCity]);

        public ValueTask<TownDefinition?> GetAsync(int townId, CancellationToken cancellationToken) =>
            ValueTask.FromResult<TownDefinition?>(townId == DarkCity.TownId ? DarkCity : null);

        public ValueTask<MapGeometry?> GetMapGeometryAsync(string mapPath, CancellationToken cancellationToken) =>
            ValueTask.FromResult<MapGeometry?>(null);
    }

    internal void StandInDarkCitySeriaRoom() =>
        TestGameplay.Run(Services, () =>
        {
            Get<IOnlineCharacterRuntimeDomainService>().Begin(Session, new(1, 2, 0),
                new(2, 0, 20, 20, 0), sharesTownPresence: false, hpPercent: 100);
        });

    internal async Task<CardGameStatus> RefreshCardGameNextDayAsync()
    {
        var day = Get<IDailyResetRuleService>().PeriodDay(Now);
        await WriteAsync(async () =>
        {
            var practice = CardGameProgress.Empty(day) with { Compounds = 1, SpecialWins = 8, Claimed = 3 };
            practice.Attempts[0] = 5;
            await Get<ICardGamePersistence>().SaveAsync(Session.AccountId, "initial", practice, default);
            return true;
        });
        Now = Now.AddDays(1);
        outbound.Clear();
        var state = new ScheduledTaskRunState { Requested = Now };
        await Get<ICommandBus>().SendInternalAsync(new ScheduledGameplayTaskCommand("card-game.daily-refresh", state, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                "timer:ScheduledTaskHostedService/card-game.daily-refresh", InternalCommandCancellation.BodyOnly), default);
        return Assert.Single(SelectedMessages.OfType<CardGameStatusMessage>()).Status;
    }
}
