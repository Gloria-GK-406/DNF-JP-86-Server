using System.Runtime.ExceptionServices;

namespace Dfo.Server.Application.Sessions.Lifecycle;

/// <summary>Hands a settled departure to each of a domain's sinks.</summary>
/// <remarks>
/// Each sink is on its own: one that throws neither keeps the others from the departure nor is lost, so every
/// failure is collected and rethrown once all have been tried, which fails the step that handed them over.
/// </remarks>
internal static class SessionDepartureSinks
{
    public static async ValueTask EachAsync<TSink>(IEnumerable<TSink> sinks, Func<TSink, ValueTask> handOver,
        Action<TSink, Exception>? failed = null)
    {
        List<Exception>? failures = null;
        foreach (var sink in sinks)
        {
            try
            {
                await handOver(sink).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                failed?.Invoke(sink, error);
                (failures ??= []).Add(error);
            }
        }

        Throw(failures);
    }

    /// <summary>Rethrows what <see cref="EachAsync{TSink}"/> collected: one failure as it is, several together.</summary>
    public static void Throw(IReadOnlyList<Exception>? failures)
    {
        if (failures is null || failures.Count == 0) return;
        if (failures.Count == 1) ExceptionDispatchInfo.Throw(failures[0]);
        throw new AggregateException(failures);
    }
}
