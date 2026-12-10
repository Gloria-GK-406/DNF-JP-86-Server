using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteDiceBoardPersistence(SqliteDatabase database) : IDiceBoardPersistence
{
    public async ValueTask<DiceBoardProgress?> ReadAsync(AccountId account, string season, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT game_day, position, laps, used_rolls, turn, bonus_session
            FROM event_dice_board WHERE account_id = @account AND season_id = @season;
            """, p => Bind(p, account, season), row => new DiceBoardProgress(row.GetInt32(0), row.GetInt32(1),
            row.GetInt32(2), row.GetInt32(3), row.GetInt64(4), row.IsDBNull(5) ? null : row.GetString(5)), ct).ConfigureAwait(false);

    public async ValueTask SaveAsync(AccountId account, string season, DiceBoardProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO event_dice_board(account_id, season_id, game_day, position, laps, used_rolls, turn, bonus_session)
            VALUES(@account, @season, @day, @position, @laps, @used, @turn, @bonus)
            ON CONFLICT(account_id, season_id) DO UPDATE SET game_day = excluded.game_day, position = excluded.position,
                laps = excluded.laps, used_rolls = excluded.used_rolls, turn = excluded.turn, bonus_session = excluded.bonus_session;
            """, p =>
        {
            Bind(p, account, season);
            p.AddWithValue("@day", progress.GameDay);
            p.AddWithValue("@position", progress.Position);
            p.AddWithValue("@laps", progress.Laps);
            p.AddWithValue("@used", progress.UsedRolls);
            p.AddWithValue("@turn", progress.Turn);
            p.AddWithValue("@bonus", (object?)progress.BonusSession ?? DBNull.Value);
        }, ct).ConfigureAwait(false);

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
    }
}
