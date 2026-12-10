using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class FarmEventInfoTests
{
    [Fact]
    public async Task Farm_public_information_follows_open_period_and_online_toggle()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(
            configureServices: ManagedEventBaselineHost.RegisterIsolatedSelection);
        const int id = 9508;
        await Change(new(id, 0, "configure", "牧场", "牧场", "培养小羊", "", "", server.Now.AddHours(-1), server.Now.AddHours(1)));
        await Change(new(id, 1, "enable"));
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.Contains(Information(), item => item.EventId == id && item.Title == "牧场");
        await Change(new(id, 2, "disable"));
        Assert.DoesNotContain(Information(), item => item.EventId == id);
        await Change(new(id, 3, "enable"));
        Assert.Single(Information(), item => item.EventId == id);

        EventInfo[] Information() => Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information;
        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }
    }
}
