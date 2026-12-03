using System.Globalization;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed partial class ManagedEventBaselineTests
{
    [Fact]
    public async Task Management_operations_keep_their_semantic_results()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        var recording = new List<string>();
        foreach (var activity in ManagedEvents.RecordedTypes)
        {
            var edit = ManagedEventBaselineHost.Edit(activity);
            var lines = new List<string>();
            await Replay("configure", EventOperation.Configure, edit);
            await Replay("enable", EventOperation.Enable);
            await Replay("stale-revision", EventOperation.Disable, revision: 1);
            await Replay("missing-start", EventOperation.Configure, edit with { Start = null });
            await Replay("missing-end", EventOperation.Configure, edit with { End = null });
            await Replay("backwards-period", EventOperation.Configure, edit with { Start = edit.End, End = edit.Start });
            await Replay("period-before-wire-range", EventOperation.Configure, edit with { Start = DateTimeOffset.UnixEpoch.AddSeconds(-1) });
            await Replay("period-after-wire-range", EventOperation.Configure, edit with { End = DateTimeOffset.FromUnixTimeSeconds((long)uint.MaxValue + 1) });
            await Replay("title-too-long", EventOperation.Configure, edit with { Title = new string('长', 81) });
            await Replay("title-with-nul", EventOperation.Configure, edit with { Title = "活动\0名称" });
            await Replay("title-with-unpaired-surrogate", EventOperation.Configure, edit with { Title = "活动\uD800名称" });
            var rates = new EventParameter.DropRates(new Dictionary<string, int> { ["world"] = 3 });
            var jobs = new EventParameter.LuckyJobs(true);
            if (activity != ManagedEvents.Drop)
                await Replay("unrelated-drop-rates", EventOperation.Configure, edit, extra: rates);
            if (activity != ManagedEvents.Lucky)
                await Replay("unrelated-lucky-jobs", EventOperation.Configure, edit, extra: jobs);
            await Replay("enable-with-config-fields", EventOperation.Enable, edit);
            await Replay("enable-with-drop-rates", EventOperation.Enable, extra: rates);
            await Replay("enable-with-lucky-jobs", EventOperation.Enable, extra: jobs);
            await Replay("unknown", EventOperation.Unknown);

            if (activity == ManagedEvents.Drop)
            {
                await Replay("invalid-rate-key", EventOperation.Configure, edit with
                {
                    Parameter = new EventParameter.DropRates(new Dictionary<string, int> { ["unknown"] = 3 }),
                });
                await Replay("rate-too-low", EventOperation.Configure, edit with
                {
                    Parameter = new EventParameter.DropRates(new Dictionary<string, int> { ["world"] = 0 }),
                });
                await Replay("rate-too-high", EventOperation.Configure, edit with
                {
                    Parameter = new EventParameter.DropRates(new Dictionary<string, int> { ["world"] = 101 }),
                });
            }
            if (activity == ManagedEvents.Lucky)
            {
                await Replay("job-out-of-range", EventOperation.Configure,
                    edit with { Parameter = new EventParameter.LuckyJobs(false, 14) });
                await Replay("duplicate-jobs", EventOperation.Configure,
                    edit with { Parameter = new EventParameter.LuckyJobs(false, 1, 1) });
                await Replay("all-jobs-with-list", EventOperation.Configure,
                    edit with { Parameter = new EventParameter.LuckyJobs(true, 1) });
                await Replay("selected-jobs-without-list", EventOperation.Configure,
                    edit with { Parameter = new EventParameter.LuckyJobs(false) });
            }
            if (activity == ManagedEvents.Attendance)
            {
                await server.RecordClearProgressAsync();
                await Replay("change-period-after-progress", EventOperation.Configure, edit with { End = edit.End!.Value.AddDays(1) });
            }

            await Replay("disable", EventOperation.Disable);
            await Replay("new-period", EventOperation.NewPeriod, edit with { End = edit.End!.Value.AddDays(2) });
            Add(recording, activity, lines);

            Task Replay(string name, EventOperation operation, EventEdit? fields = null,
                long? revision = null, EventParameter? extra = null) =>
                RecordManagementAsync(server, activity, lines, name, operation, fields, revision, extra);
        }

        await using var noJoustPvf = await ManagedEventBaselineHost.StartAsync(joustAvailable: false);
        await noJoustPvf.SetAsync(ManagedEvents.Joust, EventOperation.Configure, ManagedEventBaselineHost.Edit(ManagedEvents.Joust));
        var previous = await noJoustPvf.ReadAsync(ManagedEvents.Joust);
        Add(recording, "joust-pvf-unavailable",
            [ManagementLine("enable", previous, await noJoustPvf.ApplyAsync(ManagedEvents.Joust, EventOperation.Enable))]);
        await RecordManagementBoundariesAsync(recording);
        Match("management.replay.txt", recording);
    }

    private static async Task RecordManagementBoundariesAsync(List<string> recording)
    {
        // Use a fresh host so initial enable and accepted boundary edits retain their real revision history.
        await using var server = await ManagedEventBaselineHost.StartAsync();
        foreach (var activity in ManagedEvents.RecordedTypes)
        {
            var edit = ManagedEventBaselineHost.Edit(activity);
            var lines = new List<string>();
            await Replay("enable-before-first-configure", EventOperation.Enable);
            await Replay("configure", EventOperation.Configure, edit);

            // Title overflow is already covered by the original replay for every activity.
            await Replay("short-name-too-long", EventOperation.Configure, edit with { ShortName = new string('长', 41) });
            await Replay("description-too-long", EventOperation.Configure, edit with { Description = new string('长', 1001) });
            await Replay("start-notice-too-long", EventOperation.Configure, edit with { StartNotice = new string('长', 201) });
            await Replay("end-notice-too-long", EventOperation.Configure, edit with { EndNotice = new string('长', 201) });
            await Replay("title-blank", EventOperation.Configure, edit with { Title = " \t " });
            await Replay("title-missing", EventOperation.Configure, edit with { Title = null });
            await Replay("short-name-blank", EventOperation.Configure, edit with { ShortName = " \t " });
            await Replay("short-name-missing", EventOperation.Configure, edit with { ShortName = null });

            await Replay("title-at-limit", EventOperation.Configure, edit with { Title = new string('长', 80) });
            await Replay("short-name-at-limit", EventOperation.Configure, edit with { ShortName = new string('长', 40) });
            await Replay("description-at-limit", EventOperation.Configure, edit with { Description = new string('长', 1000) });
            await Replay("start-notice-at-limit", EventOperation.Configure, edit with { StartNotice = new string('长', 200) });
            await Replay("end-notice-at-limit", EventOperation.Configure, edit with { EndNotice = new string('长', 200) });

            if (activity is ManagedEvents.Drop or ManagedEvents.Lucky)
                await Replay("configure-without-required-parameter", EventOperation.Configure,
                    ManagedEventBaselineHost.Edit(activity, parameter: null));
            if (activity is ManagedEvents.Joust or ManagedEvents.Attendance)
            {
                await Replay("enable-before-new-period", EventOperation.Enable);
                await Replay("new-period-invalid-range", EventOperation.NewPeriod, edit with { Start = edit.End });
                await Replay("new-period-invalid-text", EventOperation.NewPeriod, edit with { Description = new string('长', 1001) });

                if (activity == ManagedEvents.Attendance)
                {
                    server.SetAttendanceDefinition(requiredClears: 5);
                    await Replay("enable-original-period-with-changed-definition", EventOperation.Enable);
                }

                await Replay("new-period-while-enabled", EventOperation.NewPeriod, edit with { End = edit.End!.Value.AddDays(1) });
                await Replay("enable-after-new-period", EventOperation.Enable);
                if (activity == ManagedEvents.Attendance)
                {
                    await Replay("disable-before-definition-unavailable", EventOperation.Disable);
                    server.SetAttendanceDefinition(requiredClears: null);
                    await Replay("enable-without-definition", EventOperation.Enable);
                }
            }

            Add(recording, $"validation-{activity}", lines);

            Task Replay(string name, EventOperation operation, EventEdit? fields = null) =>
                RecordManagementAsync(server, activity, lines, name, operation, fields);
        }
    }

    private static async Task RecordManagementAsync(ManagedEventBaselineHost server, string activity, List<string> lines,
        string name, EventOperation operation, EventEdit? fields, long? revision = null, EventParameter? extra = null)
    {
        var before = await server.ReadAsync(activity);
        var outcome = await server.ApplyAsync(activity, operation, fields, revision, extra);
        lines.Add(ManagementLine(name, before, outcome));
    }

    private static string ManagementLine(string name, EventState before, EventOutcome outcome) =>
        string.Create(CultureInfo.InvariantCulture, $"{name} | {outcome.Result} | revision={outcome.State.Revision} | enabled={outcome.State.Enabled} | status={outcome.State.Status} | period={(outcome.State.Period == before.Period ? "same" : "changed")} | {outcome.Message ?? "-"}");

    [Fact]
    public async Task Effective_gameplay_parameters_keep_their_values()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        var recording = new List<string>();
        await Capture("initial-parameter-events-off");
        var scheduled = ManagedEventBaselineHost.Edit(ManagedEvents.Fatigue) with
        {
            Start = ManagedEventBaselineHost.At.AddMinutes(1),
            End = ManagedEventBaselineHost.At.AddMinutes(2),
        };
        await server.SetAsync(ManagedEvents.Fatigue, EventOperation.Configure, scheduled);
        await server.SetAsync(ManagedEvents.Fatigue, EventOperation.Enable);
        await Capture("fatigue-enabled-before-start");
        server.Now = scheduled.Start!.Value;
        await Capture("fatigue-at-start");
        server.Now = scheduled.End!.Value;
        await Capture("fatigue-at-expiry");
        server.Now = ManagedEventBaselineHost.At;
        await server.SetAsync(ManagedEvents.Fatigue, EventOperation.Configure, ManagedEventBaselineHost.Edit(ManagedEvents.Fatigue));

        await ConfigureRates("drop-off-with-rates", new Dictionary<string, int> { ["world"] = 3 });
        await server.SetAsync(ManagedEvents.Drop, EventOperation.Enable);
        await Capture("both-open-partial-drop-rates");
        await ConfigureRates("drop-open-mixed-rates", new Dictionary<string, int>
        {
            ["monster.gold"] = 2, ["world"] = 100, ["dimension.material"] = 11, ["lostland.boss"] = 5,
        });
        await ConfigureRates("drop-open-uniform-rates", ManagedEventBaselineHost.UniformRates(4));
        await ConfigureRates("drop-open-empty-rates", new Dictionary<string, int>());
        await ConfigureRates("drop-open-explicit-default", new Dictionary<string, int> { ["world"] = 1 });
        await server.SetAsync(ManagedEvents.Fatigue, EventOperation.Disable);
        await ConfigureRates("fatigue-disabled-drop-open", new Dictionary<string, int> { ["world"] = 20 });
        await server.SetAsync(ManagedEvents.Drop, EventOperation.Disable);
        await Capture("both-disabled-after-active");

        Match("gameplay.parameters.txt", recording);

        async Task Capture(string scenario) => Add(recording, scenario, await server.GameplayParametersAsync());

        async Task ConfigureRates(string scenario, IReadOnlyDictionary<string, int> values)
        {
            await server.SetAsync(ManagedEvents.Drop, EventOperation.Configure,
                ManagedEventBaselineHost.Edit(ManagedEvents.Drop, new EventParameter.DropRates(values)));
            await Capture(scenario);
        }
    }
}
