using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Sessions.Lifecycle;

internal sealed record SweepGhostSessionsCommand : ICommand<bool>;

internal sealed class SweepGhostSessionsCommandHandler(ICommandGhostCleanup cleanup)
    : ICommandHandler<SweepGhostSessionsCommand, bool>
{
    public ValueTask<bool> HandleAsync(CommandExecutionContext context, SweepGhostSessionsCommand command, CancellationToken token) =>
        cleanup.SweepAsync(context);
}

internal interface ICommandGhostCleanup
{
    ValueTask<bool> SweepAsync(CommandExecutionContext context);
}

internal sealed class CommandGhostCleanup(GhostSessionMailbox mailbox, ICommandSessionDeparture departure) : ICommandGhostCleanup
{
    public async ValueTask<bool> SweepAsync(CommandExecutionContext context)
    {
        if (context.CommandType != typeof(SweepGhostSessionsCommand) || context.DemandRequest() is not CommandRequestContext.TrustedInternal
            { Origin.Kind: GameplayCallSource.Lifecycle, Origin.SourceConnection: null })
            throw new InvalidOperationException("Ghost cleanup requires its own internal lifecycle command.");

        foreach (var session in mailbox.Take())
        {
            try
            {
                await departure.DepartAsync(context, session, notifyOwner: false, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The request records each departure failure. Let the executor report it after the rest of the batch.
            }
        }
        return true;
    }
}

internal sealed class GhostSessionSweep(ICommandBus commands, GhostSessionMailbox mailbox, TimeProvider clock,
    ILogger<GhostSessionSweep> logger) : TypedGameplayTimerSource(commands, logger)
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(3);

    protected override string SourceName => "lifecycle:SweepGhostSessions";

    protected override async Task RunRoundAsync(GameplayCallChain root, CancellationToken token) =>
        _ = await SubmitAsync(new SweepGhostSessionsCommand(), root, SourceName, token).ConfigureAwait(false);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        long? previous = null;
        try
        {
            while (await mailbox.WaitAsync(stoppingToken).ConfigureAwait(false))
            {
                if (previous is { } last && Interval - clock.GetElapsedTime(last) is { Ticks: > 0 } delay)
                    await Task.Delay(delay, clock, stoppingToken).ConfigureAwait(false);

                try
                {
                    await RunAsync(CancellationToken.None, GameplayCallSource.Lifecycle, hosted: true).ConfigureAwait(false);
                }
                catch (Exception error) when (GameplayJob.EndedAJob(error))
                {
                    logger.LogWarning("A ghost cleanup batch failed; the next batch will still run.");
                }
                previous = clock.GetTimestamp();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (GameplayExecutorStoppedException) when (stoppingToken.IsCancellationRequested) { }
    }
}
