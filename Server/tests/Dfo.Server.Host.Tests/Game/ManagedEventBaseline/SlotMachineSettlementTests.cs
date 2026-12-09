using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class SlotMachineSettlementTests
{
    [PvfFact]
    public async Task Only_recommended_ordinary_clears_advance_the_next_town_snapshot()
    {
        const string activity = "slot-machine";
        const int grandine = 104;
        await using var server = await ManagedEventBaselineHost.StartAsync(
            realArchive: new PvfContentOptions().ResolveArchivePath()!);
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await server.SetAsync(activity, EventOperation.Configure, ManagedEventBaselineHost.Edit(activity));
        await server.SetAsync(activity, EventOperation.Enable);
        var login = server.Now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 5 : 3;

        await server.SendClearResultAsync(dungeonId: grandine, practice: true);
        await ExpectSnapshot(login, 0);
        await server.SendClearResultAsync(dungeonId: 3);
        await ExpectSnapshot(login, 0);
        await server.SendClearResultAsync(dungeonId: grandine);
        await ExpectSnapshot(login, 1);
        await server.SendClearResultAsync(dungeonId: grandine);
        await ExpectSnapshot(login + 1, 2);

        async Task ExpectSnapshot(int remaining, int clears)
        {
            var frame = Assert.Single(await server.TownReturnAsync(), line => line.Contains(" 0:03F6 ", StringComparison.Ordinal));
            Assert.EndsWith($"{remaining:X2}000000{clears:X2}00", frame);
        }
    }
}
