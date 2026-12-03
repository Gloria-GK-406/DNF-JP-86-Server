namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed partial class ManagedEventBaselineTests
{
    [Fact]
    public async Task Town_return_frames_keep_their_bytes_and_positions()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await server.ConfigureAllClosedAsync();

        var frames = new List<string>();
        Add(frames, "lucky-off", await server.TownReturnAsync());
        await server.SetAsync(ManagedEvents.Lucky, EventOperation.Configure,
            ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, new EventParameter.LuckyJobs(false, ManagedEventBaselineHost.Job)));
        await server.SetAsync(ManagedEvents.Lucky, EventOperation.Enable);
        Add(frames, "lucky-matching-job-burning-off", await server.TownReturnAsync());
        await server.EnableLuckyBurningAsync();
        Add(frames, "lucky-matching-job-burning-on", await server.TownReturnAsync());
        await server.SetAsync(ManagedEvents.Lucky, EventOperation.Configure,
            ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, new EventParameter.LuckyJobs(false, 2)));
        Add(frames, "lucky-other-job", await server.TownReturnAsync());
        await server.SetAsync(ManagedEvents.Lucky, EventOperation.Configure,
            ManagedEventBaselineHost.Edit(ManagedEvents.Lucky));
        await server.ConnectPlayerAsync(duel: true);
        Add(frames, "lucky-duel-channel", await server.TownReturnAsync());

        Match("town-return.frames.txt", frames);
    }
}
