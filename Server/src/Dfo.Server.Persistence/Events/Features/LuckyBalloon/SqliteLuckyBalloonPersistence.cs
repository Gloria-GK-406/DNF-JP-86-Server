using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteLuckyBalloonPersistence(SqliteDatabase database) : ILuckyBalloonPersistence
{
    public ValueTask<LuckyBalloonProgress?> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT day_start,week_start,daily_clears,weekly_clears,resets,dart_0,dart_1,dart_2,dart_3,popped
            FROM event_lucky_balloon WHERE account_id=@account AND season_id=@season;
            """, p => Bind(p, account, season),
            row => new LuckyBalloonProgress(row.GetInt64(0), row.GetInt64(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4),
                [row.GetInt32(5), row.GetInt32(6), row.GetInt32(7), row.GetInt32(8)], unchecked((ulong)row.GetInt64(9))), ct);

    public async ValueTask SaveAsync(AccountId account, string season, LuckyBalloonProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_lucky_balloon(account_id,season_id,day_start,week_start,daily_clears,weekly_clears,resets,
                dart_0,dart_1,dart_2,dart_3,popped)
            VALUES(@account,@season,@day,@week,@dailyClears,@weeklyClears,@resets,@dart0,@dart1,@dart2,@dart3,@popped)
            ON CONFLICT(account_id,season_id) DO UPDATE SET
                day_start=@day,week_start=@week,daily_clears=@dailyClears,weekly_clears=@weeklyClears,resets=@resets,
                dart_0=@dart0,dart_1=@dart1,dart_2=@dart2,dart_3=@dart3,popped=@popped;
            """, p =>
        {
            Bind(p, account, season);
            p.AddWithValue("@day", progress.Day);
            p.AddWithValue("@week", progress.Week);
            // The first version used this slot for the daily clears eligible for darts.
            p.AddWithValue("@dailyClears", progress.BoxesOpened);
            p.AddWithValue("@weeklyClears", progress.WeeklyClears);
            p.AddWithValue("@resets", progress.Resets);
            p.AddWithValue("@dart0", progress.Darts[0]);
            p.AddWithValue("@dart1", progress.Darts[1]);
            p.AddWithValue("@dart2", progress.Darts[2]);
            p.AddWithValue("@dart3", progress.Darts[3]);
            p.AddWithValue("@popped", unchecked((long)progress.Popped));
        }, ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
