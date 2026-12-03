namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed partial class ManagedEventBaselineTests
{
    [Fact]
    public async Task Refresh_triggers_keep_their_complete_frame_sequences()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await server.ConfigureAllClosedAsync();
        var frames = new List<string>();

        foreach (var activity in ManagedEvents.RecordedTypes)
        {
            await server.SetAsync(activity, EventOperation.Enable);
            Add(frames, $"gm-configure-{activity}", await server.ConfigureAsGmAsync(activity, ManagedEventBaselineHost.Edit(activity)));
            await server.SetAsync(activity, EventOperation.Disable);

            var scheduled = ManagedEventBaselineHost.Edit(activity) with
            {
                Start = ManagedEventBaselineHost.At.AddMinutes(1),
                End = ManagedEventBaselineHost.At.AddMinutes(2),
            };
            await server.SetAsync(activity, EventOperation.Configure, scheduled);
            await server.SetAsync(activity, EventOperation.Enable);
            Add(frames, $"reconcile-{activity}-opened", await server.ReconcileAsync(activity, scheduled.Start.Value));
            Add(frames, $"reconcile-{activity}-closed", await server.ReconcileAsync(activity, scheduled.End.Value));
            server.Now = ManagedEventBaselineHost.At;
            await server.SetAsync(activity, EventOperation.Disable);
            await server.SetAsync(activity, EventOperation.Configure, ManagedEventBaselineHost.Edit(activity));
        }

        Add(frames, "gm-configure-all-off",
            await server.ConfigureAsGmAsync(ManagedEvents.Southern, ManagedEventBaselineHost.Edit(ManagedEvents.Southern)));
        foreach (var activity in ManagedEvents.RecordedTypes)
            await server.SetAsync(activity, EventOperation.Enable);
        Add(frames, "gm-configure-all-open",
            await server.ConfigureAsGmAsync(ManagedEvents.Southern, ManagedEventBaselineHost.Edit(ManagedEvents.Southern)));

        var matching = new EventParameter.LuckyJobs(false, ManagedEventBaselineHost.Job);
        var other = new EventParameter.LuckyJobs(false, 2);
        Add(frames, "gm-lucky-matching-job", await server.ConfigureAsGmAsync(ManagedEvents.Lucky, ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, matching)));
        Add(frames, "gm-lucky-other-job", await server.ConfigureAsGmAsync(ManagedEvents.Lucky, ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, other)));

        await server.SetDungeonParticipationAsync(true);
        Add(frames, "gm-lucky-while-in-dungeon", await server.ConfigureAsGmAsync(ManagedEvents.Lucky, ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, matching)));
        await server.SetDungeonParticipationAsync(false);

        await server.ConnectPlayerAsync(duel: true);
        Add(frames, "gm-lucky-on-duel-channel", await server.ConfigureAsGmAsync(ManagedEvents.Lucky, ManagedEventBaselineHost.Edit(ManagedEvents.Lucky)));
        await server.ConnectPlayerAsync();

        var uniformRates = new EventParameter.DropRates(ManagedEventBaselineHost.UniformRates(4));
        Add(frames, "gm-drop-uniform-rate", await server.ConfigureAsGmAsync(ManagedEvents.Drop, ManagedEventBaselineHost.Edit(ManagedEvents.Drop, uniformRates)));
        var emptyRates = new EventParameter.DropRates(new Dictionary<string, int>());
        Add(frames, "gm-drop-no-increased-rate", await server.ConfigureAsGmAsync(ManagedEvents.Drop, ManagedEventBaselineHost.Edit(ManagedEvents.Drop, emptyRates)));

        server.Now = ManagedEventBaselineHost.At.AddHours(3).AddMinutes(10);
        await server.SeedJoustRoundAsync();
        Add(frames, "gm-joust-current-round", await server.ConfigureAsGmAsync(ManagedEvents.Joust, ManagedEventBaselineHost.Edit(ManagedEvents.Joust)));
        Add(frames, "claim-before-required-clears", await server.ClaimAttendanceAsync(succeeds: false));
        await server.RecordClearProgressAsync(3);
        Add(frames, "recommended-dungeon-clear-unlocks-attendance", await server.SettleClearAsync());
        Add(frames, "attendance-claim", await server.ClaimAttendanceAsync());
        Add(frames, "attendance-repeat-claim", await server.ClaimAttendanceAsync(succeeds: false));

        await using var luckyScheduled = await ManagedEventBaselineHost.StartAsync();
        await luckyScheduled.SeedPlayerAsync();
        await luckyScheduled.ConnectPlayerAsync();
        await luckyScheduled.ConfigureAllClosedAsync();
        var start = ManagedEventBaselineHost.At.AddMinutes(1);
        await luckyScheduled.SetAsync(ManagedEvents.Lucky, EventOperation.Configure,
            ManagedEventBaselineHost.Edit(ManagedEvents.Lucky, matching) with { Start = start });
        await luckyScheduled.SetAsync(ManagedEvents.Lucky, EventOperation.Enable);
        // The player's command uses the effective time window. The applied state still awaits reconciliation.
        luckyScheduled.Now = start;
        await luckyScheduled.EnableLuckyBurningAsync();
        Add(frames, "reconcile-lucky-opened-with-burning", await luckyScheduled.ReconcileAsync(ManagedEvents.Lucky, start));

        Match("refresh.frames.txt", frames);
    }
}
