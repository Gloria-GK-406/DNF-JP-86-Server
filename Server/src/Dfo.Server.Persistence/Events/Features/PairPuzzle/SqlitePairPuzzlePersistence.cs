using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqlitePairPuzzlePersistence(SqliteDatabase database) : IPairPuzzlePersistence
{
    public async ValueTask<PairPuzzleProgress?> ReadAsync(string season, AccountId account, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT day_start, granted, used, points, matched, login_claimed FROM event_pair_puzzle
            WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new PairPuzzleProgress(r.GetInt64(0), r.GetInt64(1),
                r.GetInt64(2), checked((ushort)r.GetInt32(3)), checked((ushort)r.GetInt32(4)), r.GetBoolean(5)), ct);

    public async ValueTask SaveAsync(string season, AccountId account, PairPuzzleProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_pair_puzzle(season_id, account_id, day_start, granted, used, points, matched, login_claimed)
            VALUES(@season, @account, @day, @granted, @used, @points, @matched, @loginClaimed)
            ON CONFLICT(season_id, account_id) DO UPDATE SET day_start=excluded.day_start, granted=excluded.granted,
                used=excluded.used, points=excluded.points, matched=excluded.matched, login_claimed=excluded.login_claimed;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@day", progress.Day);
            p.AddWithValue("@granted", progress.Granted);
            p.AddWithValue("@used", progress.Used);
            p.AddWithValue("@points", (int)progress.Points);
            p.AddWithValue("@matched", (int)progress.Matched);
            p.AddWithValue("@loginClaimed", progress.LoginClaimed);
        }, ct);

    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_pair_puzzle WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), _ => new Marker(), ct) is not null;

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }

    private sealed record Marker;
}
