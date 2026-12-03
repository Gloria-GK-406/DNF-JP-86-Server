using System.Globalization;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteYundyRunAdmissionStore(SqliteDatabase database) : IYundyRunAdmissionStore
{
    public async ValueTask<bool> TryConsumeAsync(AccountId account, DateOnly day, DungeonRunId run, int limit, CancellationToken ct) =>
        await database.ExecuteAsync(
            """
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id)
            SELECT @event,@day,@account,@run
            WHERE (SELECT COUNT(*) FROM event_consumed_runs
                WHERE event_id=@event AND season_id=@day AND account_id=@account)<@limit
            ON CONFLICT DO NOTHING;
            """,
            p =>
            {
                p.AddWithValue("@event", YundyRun.DungeonId);
                p.AddWithValue("@day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                p.AddWithValue("@account", account.Value);
                p.AddWithValue("@run", run.Value.ToString("N"));
                p.AddWithValue("@limit", limit);
            }, ct).ConfigureAwait(false) == 1;
}
