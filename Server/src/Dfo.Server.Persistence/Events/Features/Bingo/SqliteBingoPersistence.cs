using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteBingoPersistence(SqliteDatabase database) : IBingoPersistence
{
    public ValueTask<BingoProgress?> ReadAsync(AccountId account, string season, int week, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT board, marks, claimed_stages, game_day, earned, cubes
            FROM event_bingo_progress WHERE account_id=@account AND season_id=@season AND week_day=@week;
            """, p => Bind(p, account, season, week),
            r => new BingoProgress(r.GetFieldValue<byte[]>(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3),
                r.GetInt32(4), r.GetInt32(5)), ct);

    public async ValueTask SaveAsync(AccountId account, string season, int week, BingoProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_bingo_progress(account_id, season_id, week_day, board, marks, claimed_stages, game_day, earned, cubes)
            VALUES (@account, @season, @week, @board, @marks, @claimed, @day, @earned, @cubes)
            ON CONFLICT(account_id, season_id, week_day) DO UPDATE SET
                marks=excluded.marks, claimed_stages=excluded.claimed_stages, game_day=excluded.game_day,
                earned=excluded.earned, cubes=excluded.cubes;
            """, p =>
            {
                Bind(p, account, season, week);
                p.AddWithValue("@board", progress.Board);
                p.AddWithValue("@marks", progress.Marks);
                p.AddWithValue("@claimed", progress.ClaimedStages);
                p.AddWithValue("@day", progress.Day);
                p.AddWithValue("@earned", progress.Earned);
                p.AddWithValue("@cubes", progress.Cubes);
            }, ct);

    private static void Bind(SqliteParameterCollection p, AccountId account, string season, int week)
    {
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@season", season);
        p.AddWithValue("@week", week);
    }
}
