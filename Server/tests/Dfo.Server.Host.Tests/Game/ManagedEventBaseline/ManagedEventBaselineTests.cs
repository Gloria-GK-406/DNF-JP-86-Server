namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed partial class ManagedEventBaselineTests
{
    [Fact]
    public async Task Entry_frames_keep_their_bytes_and_batch_positions()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        var frames = new List<string>();
        Add(frames, "no-activity-snapshot", await server.EntryAsync(withoutSnapshot: true));
        Add(frames, "initial-defaults", await server.EntryAsync());
        await server.ConfigureAllClosedAsync();

        foreach (var activity in ManagedEvents.RecordedTypes)
        {
            await server.SetAsync(activity, EventOperation.Enable);
            Add(frames, $"only-{activity}-open", await server.EntryAsync());
            await server.SetAsync(activity, EventOperation.Disable);
        }

        Add(frames, "configured-all-off", await server.EntryAsync());
        foreach (var activity in ManagedEvents.RecordedTypes)
            await server.SetAsync(activity, EventOperation.Enable);
        Add(frames, "all-open", await server.EntryAsync());

        server.Now = ManagedEventBaselineHost.At.AddHours(3).AddMinutes(10);
        await server.SeedJoustRoundAsync();
        Add(frames, "joust-current-round", await server.EntryAsync());

        await server.RecordClearProgressAsync(4);
        Add(frames, "attendance-claimable", await server.EntryAsync());
        await server.ClaimAttendanceAsync();
        Add(frames, "attendance-already-claimed", await server.EntryAsync());

        await CaptureEdit(ManagedEvents.Lucky, "lucky-matching-job", new EventParameter.LuckyJobs(false, ManagedEventBaselineHost.Job));
        await server.EnableLuckyBurningAsync();
        Add(frames, "lucky-matching-job-burning", await server.EntryAsync());
        await CaptureEdit(ManagedEvents.Lucky, "lucky-other-job", new EventParameter.LuckyJobs(false, 2));
        await server.SetAsync(ManagedEvents.Lucky, EventOperation.Configure, ManagedEventBaselineHost.Edit(ManagedEvents.Lucky));
        Add(frames, "lucky-duel-channel", await server.EntryAsync(duel: true));
        await CaptureEdit(ManagedEvents.Drop, "drop-uniform-rate", new EventParameter.DropRates(ManagedEventBaselineHost.UniformRates(4)));
        await CaptureEdit(ManagedEvents.Drop, "drop-no-increased-rate", new EventParameter.DropRates(new Dictionary<string, int>()));

        await using var noRaid = await ManagedEventBaselineHost.StartAsync(raidChannel: false);
        await noRaid.SeedPlayerAsync();
        await noRaid.ConfigureAllClosedAsync();
        Add(frames, "configured-all-off-without-raid-channel", await noRaid.EntryAsync());

        Match("entry.frames.txt", frames);

        async Task CaptureEdit(string activity, string scenario, EventParameter parameter)
        {
            await server.SetAsync(activity, EventOperation.Configure, ManagedEventBaselineHost.Edit(activity, parameter));
            Add(frames, scenario, await server.EntryAsync());
        }
    }

    private static void Add(List<string> recording, string scenario, IEnumerable<string> lines)
    {
        if (recording.Count > 0) recording.Add("");
        recording.Add($"[{scenario}]");
        recording.AddRange(lines);
    }

    private static void Match(string name, List<string> recording)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (!File.Exists(Path.Combine(directory.FullName, "Dfo.Server.Host.Tests.csproj"))) continue;
            var path = Path.Combine(directory.FullName, "Game", "ManagedEventBaseline", name);
            if (Environment.GetEnvironmentVariable(ManagedEvents.UpdateVariable) == "1")
                File.WriteAllText(path, string.Join('\n', recording) + "\n");

            var update = $"From the repository root, run: {ManagedEvents.RegenerateCommand}. Review the recording diff.";
            Assert.True(File.Exists(path), $"Managed event recording {name} is missing. {update}");
            try
            {
                Assert.Equal(File.ReadAllLines(path), recording);
            }
            catch (Xunit.Sdk.EqualException error)
            {
                Assert.Fail($"Managed event recording {name} differs. {update}\n{error.Message}");
            }
            return;
        }
        throw new DirectoryNotFoundException("The activity baseline tests require the Dfo.Server.Host.Tests source directory.");
    }
}
