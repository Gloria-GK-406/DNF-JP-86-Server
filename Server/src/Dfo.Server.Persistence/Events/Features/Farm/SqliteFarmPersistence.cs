using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteFarmPersistence(SqliteDatabase database) : IFarmPersistence
{
    public ValueTask<FarmProgress?> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT level, score, timer_seconds, plots, day, feed_claims FROM event_farm_growth
            WHERE account_id=@account AND season_id=@season;
            """, p => Bind(p, account, season), r => new FarmProgress(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2),
                r.GetFieldValue<byte[]>(3), r.GetInt64(4), r.GetInt32(5)), ct);

    public async ValueTask SaveAsync(AccountId account, string season, FarmProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_farm_growth(account_id, season_id, level, score, timer_seconds, plots, day, feed_claims)
            VALUES (@account, @season, @level, @score, @next, @plots, @day, @claims)
            ON CONFLICT(account_id, season_id) DO UPDATE SET level=excluded.level, score=excluded.score,
                timer_seconds=excluded.timer_seconds, plots=excluded.plots, day=excluded.day, feed_claims=excluded.feed_claims;
            """, p =>
            {
                Bind(p, account, season);
                p.AddWithValue("@level", progress.Level);
                p.AddWithValue("@score", progress.Score);
                p.AddWithValue("@next", progress.TimerSeconds);
                p.AddWithValue("@plots", progress.Plots);
                p.AddWithValue("@day", progress.Day);
                p.AddWithValue("@claims", progress.FeedClaims);
            }, ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
