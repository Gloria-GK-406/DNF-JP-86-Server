using Dfo.Server.Abstractions.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteDailyAttendancePersistence(SqliteDatabase database) : IDailyAttendancePersistence
{
    public async ValueTask<bool> HasProgressAsync(int eventId, string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_attendance_day WHERE event_id=@event AND season_id=@season LIMIT 1;",
            parameters =>
            {
                parameters.AddWithValue("@event", eventId);
                parameters.AddWithValue("@season", season);
            }, _ => new object(), ct) is not null;

    public async ValueTask<DailyAttendanceProgress> ReadAsync(DailyAttendanceKey key, DateOnly day, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT COALESCE(SUM(attended), 0),
                   COALESCE(MAX(CASE WHEN business_day=@day THEN clears END), 0),
                   COALESCE(MAX(CASE WHEN business_day=@day THEN attended END), 0),
                   (SELECT COALESCE(SUM(1 << stage), 0) FROM event_attendance_stage
                    WHERE event_id=@event AND season_id=@season AND account_id=@account)
              FROM event_attendance_day WHERE event_id=@event AND season_id=@season AND account_id=@account;
            """, parameters =>
            {
                Bind(parameters, key);
                parameters.AddWithValue("@day", day.DayNumber);
            }, row => new DailyAttendanceProgress(row.GetInt32(0), row.GetInt32(1), row.GetBoolean(2), row.GetInt32(3)), ct))!;

    public async ValueTask<bool> ConsumeRunAsync(DailyAttendanceKey key, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id, season_id, account_id, run_id)
            VALUES(@event, @season, @account, @run) ON CONFLICT DO NOTHING;
            """, parameters =>
            {
                Bind(parameters, key);
                parameters.AddWithValue("@run", run.ToString("N"));
            }, ct) == 1;

    public async ValueTask SaveDayAsync(DailyAttendanceKey key, DateOnly day, int clears, bool attended, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_attendance_day(event_id, season_id, account_id, business_day, clears, attended)
            VALUES(@event, @season, @account, @day, @clears, @attended)
            ON CONFLICT(event_id, season_id, account_id, business_day)
            DO UPDATE SET clears=excluded.clears, attended=excluded.attended;
            """, parameters =>
            {
                Bind(parameters, key);
                parameters.AddWithValue("@day", day.DayNumber);
                parameters.AddWithValue("@clears", clears);
                parameters.AddWithValue("@attended", attended);
            }, ct);

    public async ValueTask<bool> ClaimStageAsync(DailyAttendanceKey key, int stage, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_attendance_stage(event_id, season_id, account_id, stage)
            VALUES(@event, @season, @account, @stage) ON CONFLICT DO NOTHING;
            """, parameters =>
            {
                Bind(parameters, key);
                parameters.AddWithValue("@stage", stage);
            }, ct) == 1;

    private static void Bind(SqliteParameterCollection parameters, DailyAttendanceKey key)
    {
        parameters.AddWithValue("@event", key.EventId);
        parameters.AddWithValue("@season", key.SeasonId);
        parameters.AddWithValue("@account", key.Account.Value);
    }
}
