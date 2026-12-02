using System.Collections.Concurrent;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Execution;

[Trait("Category", "Unit")]
public sealed class GhostSessionSweepTests
{
    [Fact]
    public async Task First_batch_runs_on_signal_and_the_next_merges_exact_identities_at_three_minutes()
    {
        var trace = new Departures();
        await using var host = new TimerSourceHost(services => services.AddSingleton<ISessionDepartureParticipant>(trace));
        var mailbox = host.Services.GetRequiredService<GhostSessionMailbox>();
        var old = SelectedSessionIdentity.Create(new(1), new(1), new("same-role"), 1, 10011);
        var newer = old with { ConnectionGeneration = 2 };

        await host.StartAsync(host.Hosted(nameof(GhostSessionSweep)));
        Record(old, old with { });
        await UntilAsync(() => host.Queue.Ran.Count(job => job.CommandType == "lifecycle:SweepGhostSessions") == 1);
        Assert.Equal([old], trace.Seen);

        Record(old, newer, newer with { });
        await UntilAsync(() => host.Clock.ActiveTimers == 1);
        host.Clock.Advance(TimeSpan.FromMinutes(3) - TimeSpan.FromSeconds(1));
        Assert.Single(trace.Seen);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await UntilAsync(() => host.Queue.Ran.Count(job => job.CommandType == "lifecycle:SweepGhostSessions") == 2);
        Assert.Equal(3, trace.Seen.Count);
        Assert.Equal(2, trace.Seen.Count(session => session == old));
        Assert.Contains(newer, trace.Seen);
        Assert.Contains(host.Services.GetServices<IGameplayProducerDrain>(), producer => producer is GhostSessionSweep);

        void Record(params SelectedSessionIdentity[] sessions) => TestGameplay.Run(host.Services, () =>
        {
            mailbox.Reserve(sessions.Length);
            foreach (var session in sessions)
                mailbox.Add(session);
            mailbox.Wake();
        });
    }

    [Fact]
    public async Task A_delivery_failure_does_not_discard_later_identities_from_the_batch()
    {
        var trace = new Departures();
        await using var host = new TimerSourceHost(services =>
        {
            services.AddSingleton<ISessionDepartureParticipant>(trace);
            services.AddSingleton<ISessionDepartureNoticeDelivery, FirstDeliveryFails>();
        });
        var mailbox = host.Services.GetRequiredService<GhostSessionMailbox>();
        var first = SelectedSessionIdentity.Create(new(1), new(1), new("first"), 1, 10011);
        var next = SelectedSessionIdentity.Create(new(2), new(2), new("next"), 2, 10011);

        TestGameplay.Run(host.Services, () =>
        {
            mailbox.Reserve(2);
            mailbox.Add(first);
            mailbox.Add(next);
            mailbox.Wake();
        });
        await host.StartAsync(host.Hosted(nameof(GhostSessionSweep)));
        await UntilAsync(() => host.Queue.Ran.Any(job => job.CommandType == "lifecycle:SweepGhostSessions"));
        Assert.Equal(2, trace.Seen.Count);
        Assert.Contains(first, trace.Seen);
        Assert.Contains(next, trace.Seen);
        Assert.Contains(host.Queue.Ran, job => job.CommandType == "lifecycle:SweepGhostSessions" && !job.Completed);

        TestGameplay.Run(host.Services, () =>
        {
            mailbox.Reserve(1);
            mailbox.Add(next);
            mailbox.Wake();
        });
        await UntilAsync(() => host.Clock.ActiveTimers == 1);
        host.Clock.Advance(TimeSpan.FromMinutes(3));
        await UntilAsync(() => trace.Seen.Count == 3);
        await UntilAsync(() => host.Queue.Ran.Any(job => job.CommandType == "lifecycle:SweepGhostSessions" && job.Completed));
    }

    private sealed class FirstDeliveryFails : ISessionDepartureNoticeDelivery
    {
        private bool failed;

        public ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken)
        {
            if (failed) return ValueTask.CompletedTask;
            failed = true;
            return ValueTask.FromException(new IOException("Injected departure delivery failure."));
        }
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
            await Task.Delay(TimeSpan.FromMilliseconds(5), timeout.Token);
    }

    private sealed class Departures : ISessionDepartureParticipant
    {
        public ConcurrentQueue<SelectedSessionIdentity> Seen { get; } = new();

        public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

        public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
        {
            Seen.Enqueue(capture.Session);
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        }
    }
}
