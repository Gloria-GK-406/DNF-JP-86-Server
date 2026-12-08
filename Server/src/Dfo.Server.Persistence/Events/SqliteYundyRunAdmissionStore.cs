using System.Globalization;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteYundyRunAdmissionStore(SqliteDatabase database) : IYundyRunAdmissionStore
{
    private const string ConsumedForDay = """
        SELECT COUNT(*) FROM event_consumed_runs WHERE event_id=@event AND season_id=@day AND account_id=@account
        """;

    public ValueTask<int> ReadConsumedAsync(AccountId account, DateOnly day, CancellationToken ct) =>
        database.ReadAsync(async (command, token) =>
        {
            command.CommandText = ConsumedForDay;
            BindDay(command.Parameters, account, day);
            return checked((int)(long)(await command.ExecuteScalarAsync(token).ConfigureAwait(false)
                ?? throw new InvalidDataException("YundyRun consumption count is missing.")));
        }, ct);

    public async ValueTask<bool> TryConsumeAsync(AccountId account, DateOnly day, DungeonRunId run, int limit, CancellationToken ct) =>
        await database.ExecuteAsync(
            $"""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id)
            SELECT @event,@day,@account,@run
            WHERE ({ConsumedForDay})<@limit
            ON CONFLICT DO NOTHING;
            """,
            p =>
            {
                BindDay(p, account, day);
                p.AddWithValue("@run", run.Value.ToString("N"));
                p.AddWithValue("@limit", limit);
            }, ct).ConfigureAwait(false) == 1;

    private static void BindDay(SqliteParameterCollection parameters, AccountId account, DateOnly day)
    {
        parameters.AddWithValue("@event", YundyRun.DungeonId);
        parameters.AddWithValue("@day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        parameters.AddWithValue("@account", account.Value);
    }
}
