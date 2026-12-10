using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteBingoNativePersistence(SqliteDatabase database) : IBingoNativePersistence
{
    public ValueTask<BingoNativeProgress?> ReadAsync(AccountId account, string season, int week, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT board_key, marks, game_day, awarded, cleared_runs, reset_used, claimed_through
              FROM event_bingo_native WHERE account_id=@account AND season_id=@season AND week_day=@week;
            """, p => Bind(p, account, season, week),
            r => new BingoNativeProgress((byte)r.GetInt32(0), r.GetFieldValue<byte[]>(1), r.GetInt32(2), r.GetInt32(3),
                r.GetInt32(4), r.GetBoolean(5), r.GetInt32(6)), ct);

    public async ValueTask SaveAsync(AccountId account, string season, int week, BingoNativeProgress progress,
        CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_bingo_native(account_id, season_id, week_day, board_key, marks, game_day, awarded,
                cleared_runs, reset_used, claimed_through)
            VALUES(@account, @season, @week, @key, @marks, @day, @awarded, @clears, @reset, @claimed)
            ON CONFLICT(account_id, season_id, week_day) DO UPDATE SET board_key=excluded.board_key,
                marks=excluded.marks, game_day=excluded.game_day, awarded=excluded.awarded, cleared_runs=excluded.cleared_runs,
                reset_used=excluded.reset_used, claimed_through=excluded.claimed_through;
            """, p =>
            {
                Bind(p, account, season, week);
                p.AddWithValue("@key", progress.BoardKey);
                p.AddWithValue("@marks", progress.Marks);
                p.AddWithValue("@day", progress.Day);
                p.AddWithValue("@awarded", progress.Awarded);
                p.AddWithValue("@clears", progress.Clears);
                p.AddWithValue("@reset", progress.ResetUsed ? 1 : 0);
                p.AddWithValue("@claimed", progress.ClaimedThrough);
            }, ct);

    private static void Bind(SqliteParameterCollection p, AccountId account, string season, int week)
    {
        p.AddWithValue("@account", account.Value);
        p.AddWithValue("@season", season);
        p.AddWithValue("@week", week);
    }
}
