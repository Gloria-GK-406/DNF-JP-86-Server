using Dfo.Server.Data.Events;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class FarmClearTests
{
    [Fact]
    public async Task Recommended_clear_grants_cotton_once_and_practice_does_not()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPumpkinPlayerAsync();
        await server.SettlePumpkinClearAsync();
        Assert.Equal(0, await server.PumpkinHoldingAsync(10005976));
        using var configure = await server.ChangeAsGmAsync(new EventChange(9508, 0, "configure", "Farm", "Farm", "", "", "",
            server.Now.AddDays(-1), server.Now.AddDays(1)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        using var enable = await server.ChangeAsGmAsync(new EventChange(9508, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        await server.SettlePumpkinClearAsync();
        Assert.Equal(1, await server.PumpkinHoldingAsync(10005976));
        await server.SettlePumpkinClearAsync();
        Assert.Equal(2, await server.PumpkinHoldingAsync(10005976));
        Assert.Equal(new[] { "2" }, await server.PumpkinSqlAsync("SELECT count(*) FROM event_consumed_runs WHERE event_id=9508;"));
        await server.SendClearResultAsync(practice: true);
        Assert.Equal(2, await server.PumpkinHoldingAsync(10005976));
    }
}
